using System.Collections.Generic;
using System.Linq;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Checks")]

namespace BetterCounter;

// Prices are whole credits for the entire item or stack, just like the tablet.
internal sealed class Pick
{
    internal readonly GameItem Item;
    internal readonly long Price;
    internal readonly int Cells, Heat;

    internal Pick(GameItem item, long price, int cells, int heat)
    {
        Item = item;
        Price = price;
        Cells = cells;
        Heat = heat;
    }
}

// Keep a path to the winning combination without copying lists for each candidate.
internal sealed class Plan
{
    internal readonly Pick Pick;
    internal readonly Plan Prior;
    internal readonly int Cells, Heat;

    private Plan(Pick pick = null, Plan prior = null)
    {
        Pick = pick;
        Prior = prior;
        Cells = (pick?.Cells ?? 0) + (prior?.Cells ?? 0);
        Heat = (pick?.Heat ?? 0) + (prior?.Heat ?? 0);
    }

    // Plan for the buyer's whole budget. The counter is not a limit here: a buyer stays after a
    // sale, so goods that do not fit at once go up in a later pass.
    //
    // Weigh two plans. The storage-first plan starts with the lowest price per occupied block and
    // spends the rest for the highest total. The open plan is the highest total with no forced
    // start. Storage-first wins unless it gives up more credits than the extra blocks it clears
    // are worth, pricing a block at what that first pick earns per block. A bulky cheap item still
    // leads when the totals are close, but it can no longer shut out most of a buyer's budget.
    internal static List<Pick> Fill(IEnumerable<Pick> choices, long budget, bool variety, bool single)
    {
        var sorted = choices.Where(p => p.Price <= budget)
            .OrderBy(p => (decimal)p.Price / p.Cells).ThenBy(p => p.Heat).ThenByDescending(p => p.Price).ToList();
        if (sorted.Count == 0) return sorted;
        var first = sorted[0];
        var led = new List<Pick> { first };
        List<Pick> open;
        if (single)
            open = sorted.OrderByDescending(p => p.Price).ThenByDescending(p => p.Cells).ThenBy(p => p.Heat).Take(1).ToList();
        else
        {
            led.AddRange(Best(sorted.Skip(1).Where(p => !variety || p.Item.identifier != first.Item.identifier),
                budget - first.Price, variety));
            open = Best(sorted, budget, variety);
        }
        long lost = open.Sum(p => p.Price) - led.Sum(p => p.Price);
        int cleared = led.Sum(p => p.Cells) - open.Sum(p => p.Cells);
        return lost * first.Cells <= cleared * first.Price ? led : open;
    }

    private static bool Better(Plan next, Plan old) =>
        old == null || next.Cells > old.Cells || (next.Cells == old.Cells && next.Heat < old.Heat);

    // The highest payable total. Ties favor more occupied blocks, then cooler goods.
    private static List<Pick> Best(IEnumerable<Pick> choices, long budget, bool variety)
    {
        var result = new List<Pick>();
        var rest = choices.Where(p => p.Price <= budget).ToList();
        if (rest.Count == 0) return result;
        // Candidates of the same type compete for a single place for variety buyers.
        var groups = rest.GroupBy(p => variety ? (object)p.Item.identifier : p).ToList();
        // A buyer who can pay for everything needs no search.
        if (groups.Sum(g => g.Max(p => p.Price)) <= budget)
            return groups.Select(g => g.OrderByDescending(p => p.Price).ThenByDescending(p => p.Cells)
                .ThenBy(p => p.Heat).First()).ToList();
        // One entry per reachable total. Read each round from a copy so a group adds one pick at most.
        var plans = new Dictionary<long, Plan> { [0] = new Plan() };
        foreach (var group in groups)
        {
            var before = plans.ToList();
            foreach (var pick in group)
            foreach (var pair in before)
            {
                long price = pair.Key + pick.Price;
                if (price > budget) continue;
                var next = new Plan(pick, pair.Value);
                if (Better(next, plans.TryGetValue(price, out var old) ? old : null)) plans[price] = next;
            }
        }
        var best = plans[plans.Keys.Max()];
        for (; best.Pick != null; best = best.Prior) result.Add(best.Pick);
        return result;
    }

    // A full offer still has alternatives. Only the replacement's final total matters.
    internal static IEnumerable<Pick> Swaps(IEnumerable<Pick> picks, long available, GameItem previous) =>
        picks.Where(p => p.Price <= available)
            .OrderByDescending(p => p.Item == previous).ThenByDescending(p => p.Price)
            .ThenBy(p => p.Heat).ThenByDescending(p => p.Cells);
}
