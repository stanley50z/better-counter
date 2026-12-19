using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterCounter;

// One offer belongs to one buyer. All positions are in-memory references, never save data.
internal sealed class Offer
{
    internal readonly StoreClient Buyer;
    private readonly GameGridInventory counter, storage;
    private readonly Stack<List<Move>> actions = new Stack<List<Move>>();
    private long Budget => Buyer.useClientBudget ? Buyer.GetBudget() : long.MaxValue;
    private List<GameItem> Listed => counter.childItems.Where(i => GeneralHelper.IsItemOwned(i) &&
        !ItemPinHelper.IsPinned(i) && Buyer.IsClientBuyingThisItem(i)).ToList();
    private readonly Func<GameItem,long> onCounter;
    private long Total => Listed.Sum(onCounter);
    internal bool CanUndo => actions.Count > 0 && actions.Peek().All(m => m.Current &&
        !ItemPinHelper.IsPinned(m.Incoming) && !ItemPinHelper.IsPinned(m.Outgoing));

    internal Offer(StoreClient buyer, GameGridInventory counter, GameGridInventory storage, Func<GameItem,long> onCounter)
    {
        Buyer = buyer;
        this.counter = counter;
        this.storage = storage;
        this.onCounter = onCounter;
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

    // Walk the desk and its storage tabs. Leave installed parts and occupied containers in place.
    private IEnumerable<Pick> Stock(GameItem replacing)
    {
        var used = Listed.Where(i => i != replacing).ToList();
        if (Buyer.isMultiBuyDisabled && used.Count != 0) yield break;
        var price = Prices();
        bool security = Buyer.isSecurity || Buyer.clientFaction == "FACTION_SECURITY";
        foreach (var item in GraphUtils.FindAllChildrenType<GameItem>(storage))
        {
            if (!(item.parentInventory is GameGridInventory) || !Allowed(item, security) || !item.MayRemove()) continue;
            if (GraphUtils.FindParentsType<GameItem>(item).Any(parent =>
                ItemPinHelper.IsPinned(parent) || GeneralHelper.IsItemLocked(parent) || LockHelper.IsCurrentlyLocked(parent) ||
                (parent.IsGameItemType("MACHINE") && !parent.IsGameItemType("STORAGE")))) continue;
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

    // One click is one undo step. Replan around blocked spaces and actual sale prices.
    internal void Fill()
    {
        var stock = Stock(null).ToList();
        var batch = new List<Move>();
        while (stock.Count != 0)
        {
            var area = counter.inventoryShape;
            int space = area.width * area.height - counter.childItems.Sum(i => i.GetModifiedItemSize());
            var plan = Plan.Fill(stock, Budget - Total, space, Buyer.isRequireVariety, Buyer.isMultiBuyDisabled);
            if (plan.Count == 0) break;
            foreach (var pick in plan.OrderByDescending(p => p.Cells))
            {
                stock.Remove(pick);
                var item = pick.Item;
                if (item.parentInventory == null || !Buyer.IsClientBuyingThisItem(item)) continue;
                var target = Place.Find(item, counter);
                if (target == null) continue;
                var move = new Move(item, target);
                if (!TryStage(move)) continue;
                if (batch.Count == 0) actions.Push(batch);
                batch.Add(move);
                if (Buyer.isMultiBuyDisabled || Total >= Budget) return;
                if (Buyer.isRequireVariety) stock.RemoveAll(p => p.Item.identifier == item.identifier);
            }
        }
    }

    // Prefer returning the old item to the exact slot it came from, even on another tab.
    private Move Exchange(GameItem old, GameItem next)
    {
        var target = Place.Find(next, counter, old, Place.Of(old));
        if (target == null) return null;
        var origin = actions.SelectMany(a => a).FirstOrDefault(m => m.Incoming == old)?.From;
        Place home = origin == null || (origin.Grid != storage && !GraphUtils.FindParentEquals(origin.Grid, storage))
            ? null : Place.Find(old, origin.Grid, next, origin);
        home ??= Place.Find(old, (GameGridInventory)next.parentInventory, next, Place.Of(next));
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
