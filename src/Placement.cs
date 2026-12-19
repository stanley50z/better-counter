using System;
using System.Collections.Generic;

namespace BetterCounter;

// An exact grid position, including rotation and flip. Never split or merge stacks.
internal sealed class Place
{
    internal readonly GameGridInventory Grid;
    internal readonly GridShape Shape;

    private Place(GameGridInventory grid, GridShape shape)
    {
        Grid = grid;
        Shape = shape.Clone();
    }

    internal static Place Of(GameItem item) => new Place((GameGridInventory)item.parentInventory, item.modifiedShape);

    internal bool Contains(GameItem item)
    {
        var s = item.modifiedShape;
        return item.parentInventory == Grid && Shape.minX == s.minX && Shape.minY == s.minY &&
            Shape.orientation == s.orientation && Shape.flipped == s.flipped;
    }

    // Check prospective swaps without picking up either item or firing counter callbacks.
    // Reserved shapes are spots already promised to items that have not moved yet. Vacating
    // items are about to leave the grid, like goods a buyer is taking, so their squares count as free.
    internal static Place Find(GameItem item, GameGridInventory grid, GameItem leaving = null, Place preferred = null,
        List<GridShape> reserved = null, List<GameItem> vacating = null)
    {
        if (!grid.MayHaveValidInventorySlot(item) || !item.MayRemove() || item.MaxNumRemove() < item.unitCount)
            return null;
        var ignored = new List<GameItem>();
        if (leaving?.parentInventory == grid) ignored.Add(leaving);
        if (vacating != null) ignored.AddRange(vacating);
        bool Fits(GridShape shape)
        {
            if (reserved != null && reserved.Exists(taken => shape.Intersects(taken))) return false;
            if (!grid.CheckShapePlacement(item, shape, ignored)) return false;
            var slot = new SlotMarker { item = item, inventory = grid, itemGridShape = shape };
            return item.MaxNumAdd(slot) >= item.unitCount &&
                grid.CheckAcceptParentShapeStateModifier(item, slot, shape, item.modifiedState);
        }
        var probe = new GridShapeBuilder(item.modifiedShape);
        if (preferred?.Grid == grid && Fits(probe.SetTransform(preferred.Shape))) return new Place(grid, probe);
        var area = grid.inventoryShape;
        for (int flip = 0; flip < 2; flip++)
        for (int turn = 0; turn < 4; turn++)
        {
            probe.SetTransform(0, 0, flip == 1, turn);
            for (int y = area.minY; y + probe.globalHeight - 1 <= area.maxY; y++)
            for (int x = area.minX; x + probe.globalWidth - 1 <= area.maxX; x++)
                if (Fits(probe.SetPosition(x, y))) return new Place(grid, probe);
        }
        return null;
    }

    // Ask the inventory for a fresh slot at commit time to honor live placement rules.
    internal bool Accept(GameItem item)
    {
        var slot = Grid.TryInventorySlot(item, Shape);
        int count = item.unitCount;
        return slot != null && slot.numTransfer == count && slot.TryAcceptOnce() == count && Contains(item);
    }
}

// A compacted block holds up to 20 interchangeable units. Its count sits in a tag and unitValue
// covers the whole block, so Split and Merge use the same arithmetic as the game's own merge.
internal static class Block
{
    internal static int Count(GameItem block) => MaterialCompactorHelper.GetCount(block);

    // The game never mixes stolen and clean units, so a stolen block stays whole.
    internal static bool Divisible(GameItem item) => MaterialCompactorHelper.KindOfCompacted(item) != null &&
        Count(item) > 1 && !StolenHelper.IsStolenItem(item);

    private static void SetCount(GameItem block, int count) =>
        block.ModifyTag(MaterialCompactorHelper.COMPACTED_COUNT_INT, state => state.Enable().SetInt(count));

    private static GameItem Create(string id)
    {
        var block = DirectoryMaster.Item(id);
        GeneralHelper.SetItemOwned(block);
        return block;
    }

    // Take units out as a new block that is not in any inventory yet. Leave at least one behind.
    internal static GameItem Split(GameItem block, int units)
    {
        int count = Count(block);
        long value = block.unitValue / count * units;
        var part = Create(block.identifier);
        part.unitValue = value;
        SetCount(part, units);
        block.unitValue -= value;
        SetCount(block, count - units);
        return part;
    }

    // Put a whole part back. False when the block was sold or used up, or lacks room for all of it.
    internal static bool Merge(GameItem part, GameItem block)
    {
        int count = Count(block), units = Count(part);
        if (block.parentInventory == null || block.identifier != part.identifier || !GeneralHelper.IsItemOwned(block) ||
            StolenHelper.IsStolenItem(block) || count + units > MaterialCompactorHelper.MAX_STACK) return false;
        block.unitValue += part.unitValue;
        SetCount(block, count + units);
        part.Destroy();
        return true;
    }
}

// A fill move or a one-for-one exchange. The inverse uses the very same code as the forward move.
// A move with a Source offers part of that block. Create it once the part is on the counter.
internal sealed class Move
{
    internal readonly GameItem Incoming, Outgoing, Source;
    internal readonly Place From, To, OldCounter, ReturnTo;

    internal Move(GameItem incoming, Place to, GameItem outgoing = null, Place returnTo = null, GameItem source = null)
    {
        Incoming = incoming;
        Source = source;
        From = Place.Of(source ?? incoming);
        To = to;
        Outgoing = outgoing;
        OldCounter = outgoing == null ? null : Place.Of(outgoing);
        ReturnTo = returnTo;
    }

    internal bool Current => To.Contains(Incoming) && (Outgoing == null || ReturnTo.Contains(Outgoing));

    internal bool Apply(bool undo = false)
    {
        var a = undo ? To : From;
        var b = undo ? From : To;
        if (!a.Contains(Incoming) || !Incoming.MayRemove()) return false;
        // New stock may have occupied a vacated slot since Fill. Leave that stock
        // alone and return this item elsewhere on its original storage tab.
        if (Outgoing == null)
        {
            if (undo && Source != null && Block.Merge(Incoming, Source)) return true;
            if (b.Accept(Incoming)) return true;
            if (!undo || !a.Contains(Incoming)) return false;
            if (Place.Find(Incoming, b.Grid)?.Accept(Incoming) == true) return true;
            // A machine output never takes goods back. Use main storage, as the player would by hand.
            var storage = EmporiumEntry.Instance.invElement;
            return storage != null && !b.Grid.MayHaveValidInventorySlot(Incoming) &&
                Place.Find(Incoming, storage)?.Accept(Incoming) == true;
        }
        var c = undo ? ReturnTo : OldCounter;
        var d = undo ? OldCounter : ReturnTo;
        if (!c.Contains(Outgoing) || !Outgoing.MayRemove()) return false;

        // Use the game's swap buffer so both destinations can use the vacated squares.
        var buffer = EmporiumEntry.Instance.swapBufferElement;
        if (buffer.childItem != null) return false;
        var slot = buffer.TryFindOneValidInventorySlot(Incoming);
        if (slot == null || slot.numTransfer != Incoming.unitCount) return false;
        bool done = false;
        try
        {
            if (slot.TryAcceptOnce() == 0) return false;
            done = d.Accept(Outgoing) && b.Accept(Incoming);
            return done;
        }
        finally
        {
            if (!done)
            {
                if (d.Contains(Outgoing) && !c.Accept(Outgoing))
                    throw new InvalidOperationException("Could not restore outgoing item after a refused exchange");
                if (Incoming.parentInventory == buffer && !a.Accept(Incoming))
                    throw new InvalidOperationException("Could not restore incoming item after a refused exchange");
            }
        }
    }
}
