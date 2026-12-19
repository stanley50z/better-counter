using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterCounter;

// One offer belongs to one buyer. All positions are in-memory references, never save data.
internal sealed class Offer
{
    internal readonly StoreClient Buyer;
    private readonly GameGridInventory counter, storage;
    // Source grids besides main storage. Read on every use so a changed setting applies at once.
    private readonly Func<IEnumerable<GameGridInventory>> extra;
    private IEnumerable<GameGridInventory> Sources =>
        extra == null ? new[] { storage } : new[] { storage }.Concat(extra());
    private readonly Stack<List<Move>> actions = new Stack<List<Move>>();
    private long Budget => Buyer.useClientBudget ? Buyer.GetBudget() : long.MaxValue;
    private List<GameItem> Listed => counter.childItems.Where(i => GeneralHelper.IsItemOwned(i) &&
        !ItemPinHelper.IsPinned(i) && Buyer.IsClientBuyingThisItem(i)).ToList();
    private readonly Func<GameItem,long> onCounter;
    // The order to spend the budget in. 0 goes first: the player's favorite type, kept in storage.
    // Higher numbers come later, and goods in the display case come last.
    private readonly Func<GameItem,int> rank;
    private long Total => Listed.Sum(onCounter);
    internal bool CanUndo => actions.Count > 0 && actions.Peek().All(m => m.Current &&
        !ItemPinHelper.IsPinned(m.Incoming) && !ItemPinHelper.IsPinned(m.Outgoing));
    // Planned goods the last Fill could not fit on the counter, with their quoted credits. They
    // go up in the next pass, after the player sells this one.
    internal int Waiting { get; private set; }
    internal long WaitingCredits { get; private set; }
    // True while goods the buyer would take are on the counter.
    internal bool Loaded => Listed.Count > 0;

    internal Offer(StoreClient buyer, GameGridInventory counter, GameGridInventory storage, Func<GameItem,long> onCounter,
        Func<IEnumerable<GameGridInventory>> extra = null, Func<GameItem,int> rank = null)
    {
        Buyer = buyer;
        this.counter = counter;
        this.storage = storage;
        this.onCounter = onCounter;
        this.extra = extra;
        this.rank = rank;
    }

    // A sold pass has nothing left to undo. Call after a sale to drop the steps whose goods the
    // buyer took. The waiting count stays, so the tablet still says what the next Fill brings.
    internal void Settle()
    {
        while (actions.Count > 0 && actions.Peek().All(m => !GeneralHelper.IsItemOwned(m.Incoming))) actions.Pop();
    }

    private static bool Within(GameGridInventory grid, GameGridInventory root) =>
        grid == root || GraphUtils.FindParentEquals(grid, root);

    // Machine panels carry a role. Finished goods sit in "output" and "clean_output".
    private static bool IsOutput(GameInventory grid) =>
        (grid as PixelElement)?.handler?.parent?.FindParentElement<MachineryPanel>()?.role?.EndsWith("output") == true;

    // Follow an item up through everything that holds it. A lock protects its contents: a security
    // box, an ammo box or a locked part of a ruined machine. A pin only protects the pinned item
    // itself, so goods inside a pinned container are fair game. A machine gives up finished goods
    // only, never its modules, power source or inputs.
    private static bool Reachable(GameItem item)
    {
        for (var grid = item.parentInventory; grid != null;)
        {
            var holder = grid.GetParentItem();
            if (holder == null) break;
            if (GeneralHelper.IsItemLocked(holder) || LockHelper.IsCurrentlyLocked(holder) ||
                (holder.IsGameItemType("MACHINE") && !holder.IsGameItemType("STORAGE") && !IsOutput(grid))) return false;
            grid = holder.parentInventory;
        }
        return true;
    }

    // Check contents too. The game can charge the player for goods inside a container.
    internal static bool Allowed(GameItem item, bool security) =>
        GeneralHelper.IsItemOwned(item) && !ItemPinHelper.IsPinned(item) &&
        !ContrabandHelper.IsContraband(item) && (!security || !StolenHelper.IsStolenItem(item));

    internal static int Heat(GameItem item) =>
        StolenHelper.IsStolenItem(item) ? StolenHelper.GetFoundChance(item) : 0;

    // Use the game's pricing stages without moving stock to the counter to quote it.
    private Func<GameItem, long> Prices()
    {
        bool markup = PlayerStore.Instance.IsCurrentClientAcceptMarkup();
        int extra = Buyer.perfumeInfluence == 1 ? 15 : Buyer.perfumeInfluence == 2 ? 25 : 0;
        if (Buyer.isRequireVariety) extra += ItemFeatureList.VarietyBuyerBonus().GetCurrentValueMod();
        if (Buyer.IsTag("TOURIST") || Buyer.clientFaction == "FACTION_TOURIST")
            extra += ItemFeatureList.TouristTax().GetCurrentValueMod();
        if (HealthData.HasAnyAddiction()) extra -= PlayerStore.Instance.healthData.GetTotalAddictionPenalty();
        if (StartingPerk.IsAwfulNegotiator()) extra += ItemFeatureList.AwfulNegotiatorSellPenalty().GetCurrentValueMod();
        if (Buyer.clientFaction == "FACTION_UPPER_LEVEL" && StoreReputation.IsPerkUnlocked("UL_TIPS"))
            extra += ItemFeatureList.Pourboire().GetCurrentValueMod();

        double factor = 1;
        foreach (string id in Buyer.clientItemFeatureBuying)
        {
            if (!ItemFeatureList.SpecialFeature.TryGetValue(id, out var create)) continue;
            var feature = create();
            if (feature.GetValueStage() == ItemFeature.ValueStage.Final)
                factor *= 1 + feature.GetCurrentValueMod() / 100.0;
            else extra += feature.GetCurrentValueMod();
        }
        var bargain = BargainUIManager.Instance;
        if (bargain != null)
        {
            if (bargain.DiscountOffered) factor *= 1 - bargain.DiscountPercent / 100.0;
            if (ModReflect.Get<bool>(bargain, "markupApplied")) factor *= 1 + bargain.MarkupPercent / 100.0;
            if (ModReflect.Get<bool>(bargain, "blackmailApplied")) factor *= 1.2;
            if (ModReflect.Get<bool>(bargain, "threatenApplied")) factor *= 1.2;
        }
        return item => (long)Math.Round(item.GetCurrentValue(markup, true, true, markup, extra) * factor);
    }

    // Walk every source grid, its storage tabs, containers and machine outputs. Leave installed
    // parts and occupied containers in place.
    private IEnumerable<Pick> Stock(GameItem replacing)
    {
        var used = Listed.Where(i => i != replacing).ToList();
        if (Buyer.isMultiBuyDisabled && used.Count != 0) yield break;
        var price = Prices();
        bool security = Buyer.isSecurity || Buyer.clientFaction == "FACTION_SECURITY";
        foreach (var item in Sources.SelectMany(root => GraphUtils.FindAllChildrenType<GameItem>(root)).Distinct())
        {
            if (!(item.parentInventory is GameGridInventory) || !Allowed(item, security) || !item.MayRemove() ||
                !Reachable(item)) continue;
            if (Buyer.isRequireVariety && used.Any(i => i.identifier == item.identifier)) continue;
            if (!Buyer.IsClientBuyingThisItem(item) || Buyer.CanClientExposeAnyFeatureDeep(item)) continue;
            var contents = item.FindAllChildItems();
            if (contents.Count > 0 && (item.IsGameItemType("STORAGE") || item.IsGameItemType("MACHINE") ||
                item.IsTag("CONTAINER_TAG") || contents.Any(child => !Allowed(child, security)))) continue;
            int cells = item.GetModifiedItemSize();
            long value = price(item);
            if (value > 0 && cells > 0)
                yield return new Pick(item, value, cells, Math.Max(Heat(item), contents.Select(Heat).DefaultIfEmpty().Max()));
        }
    }

    // A new placement can change the negotiated price. Recheck it before recording a move.
    private bool TryStage(Move move)
    {
        if (!move.Apply()) return false;
        if (Total <= Budget) return true;
        if (!move.Apply(true)) throw new InvalidOperationException("Failed to return an over-budget item");
        return false;
    }

    // Spend credits and reserve counter space in the same order. Within each source and
    // preference rank, sell goods with fewer tooltip types first, even for a lower total.
    private (int rank, int types) Priority(Pick pick) =>
        (rank?.Invoke(pick.Item) ?? 0, pick.Item.GetGameItemType().Count);

    // Spend each priority group's share on whole items, then partial blocks. Units is 0 for
    // a whole item. Each Fill plans again using the actual prices on the counter.
    private List<(Pick pick, int units)> Planned(List<Pick> stock)
    {
        var plan = new List<(Pick, int)>();
        bool variety = Buyer.isRequireVariety, single = Buyer.isMultiBuyDisabled;
        long left = Budget - Total;
        var taken = new HashSet<string>();
        foreach (var group in stock.GroupBy(Priority).OrderBy(g => g.Key))
        {
            var choices = group.Where(p => !variety || !taken.Contains(p.Item.identifier)).ToList();
            var whole = Plan.Fill(choices, left, variety, single);
            foreach (var pick in whole)
            {
                plan.Add((pick, 0));
                left -= pick.Price;
                taken.Add(pick.Item.identifier);
            }
            // A buyer with no budget pays for whole blocks. Each block gives one part per Fill
            // and keeps at least one unit.
            var blocks = choices.Except(whole).Where(p => Block.Divisible(p.Item)).ToList();
            while (Buyer.useClientBudget && !(single && plan.Count > 0))
            {
                var best = blocks.Where(p => !variety || !taken.Contains(p.Item.identifier))
                    .Select(p => (pick: p, count: Block.Count(p.Item)))
                    .Select(c => (c.pick, c.count, units: (int)Math.Min(c.count - 1, left * c.count / c.pick.Price)))
                    .Where(c => c.units > 0).OrderByDescending(c => c.pick.Price * c.units / c.count).FirstOrDefault();
                if (best.pick == null) break;
                blocks.Remove(best.pick);
                plan.Add((best.pick, best.units));
                left -= best.pick.Price * best.units / best.count;
                taken.Add(best.pick.Item.identifier);
            }
            if (single && plan.Count > 0) break;
        }
        return plan;
    }

    // One click is one undo step and one pass. Reserve space for bulky goods first within each
    // priority group. Picks with no room wait for the next pass.
    internal void Fill()
    {
        Waiting = 0;
        WaitingCredits = 0;
        var batch = new List<Move>();
        // Goods on the counter leave with the sale. An item with no spot even then can never go up.
        var listed = Listed;
        var stock = Stock(null).Where(p => Place.Find(p.Item, counter, vacating: listed) != null).ToList();
        var reserved = new List<GridShape>();
        var placed = new List<(Pick pick, int units, Place place)>();
        foreach (var (pick, units) in Planned(stock).OrderBy(e => Priority(e.pick))
            .ThenByDescending(e => e.pick.Cells))
        {
            var place = Place.Find(pick.Item, counter, reserved: reserved);
            if (place == null)
            {
                Waiting++;
                WaitingCredits += units == 0 ? pick.Price : pick.Price * units / Block.Count(pick.Item);
                continue;
            }
            reserved.Add(place.Shape);
            placed.Add((pick, units, place));
        }
        // Whole items move first. A part goes last so it can shed a unit if actual prices run high.
        foreach (var (pick, units, place) in placed.OrderBy(e => e.units > 0))
        {
            var item = pick.Item;
            if (item.parentInventory == null || !Buyer.IsClientBuyingThisItem(item)) continue;
            var move = units > 0 ? StagePart(item, units, place) : new Move(item, place);
            if (move == null || (units == 0 && !TryStage(move))) continue;
            if (batch.Count == 0) actions.Push(batch);
            batch.Add(move);
        }
    }

    // A part has the shape of its block, so its spot was found with the block. The estimate can
    // round over the budget. Put the part back and try one unit fewer.
    private Move StagePart(GameItem block, int units, Place target)
    {
        for (; units > 0; units--)
        {
            var part = Block.Split(block, units);
            bool placed = target.Accept(part);
            if (placed && Total <= Budget) return new Move(part, target, source: block);
            if (!Block.Merge(part, block)) throw new InvalidOperationException("Failed to return part of a block");
            if (!placed) break;
        }
        return null;
    }

    // Prefer returning the old item to the exact slot it came from, even on another tab. The
    // replacement's own slot is the next choice, but only in main storage: goods the player never
    // put on display stay out of the display case.
    private Move Exchange(GameItem old, GameItem next)
    {
        var target = Place.Find(next, counter, old, Place.Of(old));
        if (target == null) return null;
        var origin = actions.SelectMany(a => a).FirstOrDefault(m => m.Incoming == old)?.From;
        Place home = origin == null || !Sources.Any(root => Within(origin.Grid, root))
            ? null : Place.Find(old, origin.Grid, next, origin);
        var vacated = (GameGridInventory)next.parentInventory;
        if (Within(vacated, storage)) home ??= Place.Find(old, vacated, next, Place.Of(next));
        home ??= Place.Find(old, storage, next);
        return home == null ? null : new Move(next, target, old, home);
    }

    internal IEnumerable<(Pick pick, long total, bool previous)> Replacements(GameItem old)
    {
        if (!Listed.Contains(old) || !old.MayRemove()) yield break;
        long other = Total - onCounter(old);
        var previous = actions.SelectMany(a => a).FirstOrDefault(m => m.Incoming == old)?.Outgoing;
        foreach (var pick in Plan.Swaps(Stock(old), Budget - other, previous))
            if (Exchange(old, pick.Item) != null)
                yield return (pick, other + pick.Price, pick.Item == previous);
    }

    internal bool Swap(GameItem old, GameItem next)
    {
        if (!Listed.Contains(old) || !Stock(old).Any(p => p.Item == next)) return false;
        var move = Exchange(old, next);
        if (move == null || !TryStage(move)) return false;
        actions.Push(new List<Move> { move });
        return true;
    }

    // If the player occupied an old slot, keep the still-pending moves available for retry.
    internal GameItem Undo()
    {
        if (!CanUndo) return null;
        var batch = actions.Peek();
        var previous = batch[0].Outgoing;
        while (batch.Count > 0)
        {
            int i = batch.Count - 1;
            if (!batch[i].Apply(true)) return null;
            batch.RemoveAt(i);
        }
        actions.Pop();
        return previous;
    }
}
