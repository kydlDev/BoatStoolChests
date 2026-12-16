// BoatSlots.cs - the boat chest and the stool chests of one ship, all stored in the ship's own ZDO (D-022).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     Idea S1 (D-022): the vanilla boat chest (ZDOVars.s_items of the ship ZDO) shows one view at a time: the boat
///     chest, one stool chest or the mast overview. The key <see cref="ShownHash" /> says which; the chests that are
///     not shown are kept in their own keys of the same ZDO. Slot 0 is the boat chest, slot k + 1 is stool k.
/// </summary>
internal static class BoatSlots
{
    internal const int ShowsBoat = 0;
    internal const int ShowsMast = -1;
    private const int ReadWidth = 8;
    private const int ReadHeight = 64;

    internal static readonly int ShownHash = "BoatStoolChests_shown".GetStableHashCode();
    private static readonly int BoatItemsHash = "BoatStoolChests_boatItems".GetStableHashCode();

    /// The ZDO key of stool k's chest while it is not shown.
    internal static int StoolHash(int stool)
    {
        int hash = $"BoatStoolChests_stool{stool}".GetStableHashCode();
        ModLog.Verbose($"BoatSlots.StoolHash: stool {stool}, returns {hash}");
        return hash;
    }

    /// The key where slot (0 = boat, k + 1 = stool k) is kept while it is not shown.
    internal static int SlotHash(int slot)
    {
        int hash = slot == 0 ? BoatItemsHash : StoolHash(slot - 1);
        ModLog.Verbose($"BoatSlots.SlotHash: slot {slot}, returns {hash}");
        return hash;
    }

    /// The items of a saved inventory in reading order; empty for no data.
    internal static List<ItemDrop.ItemData> Read(byte[] bytes)
    {
        var items = new List<ItemDrop.ItemData>();
        if (bytes != null && bytes.Length > 0)
        {
            var inventory = new Inventory("BoatStoolChests.read", null, ReadWidth, ReadHeight);
            inventory.Load(new ZPackage(bytes));
            items.AddRange(inventory.GetAllItems().OrderBy(i => i.m_gridPos.y).ThenBy(i => i.m_gridPos.x));
        }

        ModLog.Verbose($"BoatSlots.Read: {(bytes != null ? bytes.Length : 0)} bytes, returns {items.Count} stacks");
        return items;
    }

    /// The repack rule's view of an item.
    internal static RepackItem ToRepack(ItemDrop.ItemData item)
    {
        var repack = new RepackItem(item.m_dropPrefab != null ? item.m_dropPrefab.name : item.m_shared.m_name,
            item.m_stack, item.m_quality, item.m_variant, item.m_shared.m_maxStackSize);
        ModLog.Verbose($"BoatSlots.ToRepack: {item.m_shared.m_name}, returns stack {repack.Stack}");
        return repack;
    }

    /// Lays the items into the slots (boat chest first, then the stools) and returns one saved inventory per slot.
    internal static byte[][] Layout(IReadOnlyList<ItemDrop.ItemData> items, IReadOnlyList<SlotSize> slots)
    {
        List<SlotPlace> plan = SlotPlan.Distribute(items.Select(ToRepack).ToList(), slots);
        byte[][] result = new byte[slots.Count][];
        for (int s = 0; s < slots.Count; s++)
        {
            var mine = plan.Where(p => p.Slot == s).ToList();
            int rows = mine.Count == 0 ? 0 : mine.Max(p => p.Place.Y) + 1;
            var inventory = new Inventory("BoatStoolChests.layout", null, slots[s].Width,
                rows > slots[s].Height ? rows : slots[s].Height);
            foreach (SlotPlace place in mine)
            {
                ItemDrop.ItemData copy = items[place.Place.Source].Clone();
                copy.m_stack = place.Place.Stack;
                inventory.AddItem(copy, new Vector2i(place.Place.X, place.Place.Y));
            }

            var package = new ZPackage();
            inventory.Save(package);
            result[s] = package.GetArray();
        }

        ModLog.Verbose($"BoatSlots.Layout: {items.Count} stacks into {slots.Count} slots, returns {plan.Count} placed");
        return result;
    }

    /// The total number of items (sum of stacks) in the stacks.
    internal static int Total(IEnumerable<ItemDrop.ItemData> items)
    {
        int total = items.Sum(i => i.m_stack);
        ModLog.Verbose($"BoatSlots.Total: returns {total}");
        return total;
    }
}
