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
    internal readonly int Heat;

    private Plan(Pick pick = null, Plan prior = null)
    {
        Pick = pick;
        Prior = prior;
        Heat = (pick?.Heat ?? 0) + (prior?.Heat ?? 0);
    }

    // Take the lowest price per occupied block first. For the space left, find
    // the highest payable total, preferring cooler goods at the same total.
    internal static List<Pick> Fill(IEnumerable<Pick> choices, long budget, int space, bool variety, bool single)
    {
        var sorted = choices.Where(p => p.Cells <= space && p.Price <= budget)
            .OrderBy(p => (decimal)p.Price / p.Cells).ThenBy(p => p.Heat).ThenByDescending(p => p.Price).ToList();
        if (sorted.Count == 0) return sorted;
        var first = sorted[0];
        var result = new List<Pick> { first };
        if (single) return result;
        budget -= first.Price;
        space -= first.Cells;
        var rest = sorted.Skip(1).Where(p => p.Cells <= space && p.Price <= budget &&
            (!variety || p.Item.identifier != first.Item.identifier)).ToList();
        if (rest.Count == 0) return result;
        // Candidates of the same type compete for a single place for variety buyers.
        var groups = rest.GroupBy(p => variety ? (object)p.Item.identifier : p);
        // Visit occupied sizes backwards so a group cannot contribute twice. With no
        // binding budget only the highest-paying plan for each size can win.
        bool constrained = rest.Sum(p => p.Price) > budget;
        var plans = Enumerable.Range(0, space + 1).Select(_ => new Dictionary<long, Plan>()).ToArray();
        plans[0][0] = new Plan();
        foreach (var group in groups)
        for (int used = space - 1; used >= 0; used--)
        {
            if (plans[used].Count == 0) continue;
            foreach (var pick in group)
            {
                if (used + pick.Cells > space) continue;
                var dest = plans[used + pick.Cells];
                foreach (var pair in plans[used])
                {
                    long price = pair.Key + pick.Price;
                    if (price > budget) continue;
                    if (!constrained && dest.Count > 0)
                    {
                        long bestPrice = dest.Keys.First();
                        if (bestPrice > price) continue;
                        if (bestPrice < price) dest.Clear();
                    }
                    if (!dest.TryGetValue(price, out var old) || old.Heat > pair.Value.Heat + pick.Heat)
                        dest[price] = new Plan(pick, pair.Value);
                }
            }
        }
        var best = plans.Reverse().SelectMany(p => p).OrderByDescending(p => p.Key).First().Value;
        for (; best.Pick != null; best = best.Prior) result.Add(best.Pick);
        return result;
    }

    // A full offer still has alternatives. Only the replacement's final total matters.
    internal static IEnumerable<Pick> Swaps(IEnumerable<Pick> picks, long available, GameItem previous) =>
        picks.Where(p => p.Price <= available)
            .OrderByDescending(p => p.Item == previous).ThenByDescending(p => p.Price)
            .ThenBy(p => p.Heat).ThenByDescending(p => p.Cells);
}
