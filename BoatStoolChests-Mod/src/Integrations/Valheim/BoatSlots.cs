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

    // wider than any chest another mod makes: Inventory.Load drops stacks right of the width it was given
    private const int ReadWidth = 128;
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
            item.m_stack, item.m_quality, item.m_variant, item.m_shared.m_maxStackSize, DataKey(item));
        ModLog.Verbose($"BoatSlots.ToRepack: {item.m_shared.m_name}, returns stack {repack.Stack}");
        return repack;
    }

    /// What vanilla and mods keep per stack besides kind and count: stacks that differ here never merge (D-010).
    private static string DataKey(ItemDrop.ItemData item)
    {
        string custom = string.Join(";", item.m_customData.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}"));
        string data = $"{item.m_worldLevel}|{item.m_durability:0.##}|{item.m_crafterID}|{item.m_crafterName}|{custom}";
        ModLog.Verbose($"BoatSlots.DataKey: {item.m_shared.m_name}, returns {data}");
        return data;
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

    /// Saves the stacks in the cells they already have.
    internal static byte[] Save(IReadOnlyList<ItemDrop.ItemData> items, SlotSize size)
    {
        var inventory = new Inventory("BoatStoolChests.save", null, size.Width, size.Height);
        inventory.GetAllItems().AddRange(items);
        var package = new ZPackage();
        inventory.Save(package);
        ModLog.Verbose($"BoatSlots.Save: {items.Count} stacks, {size.Width}x{size.Height}");
        return package.GetArray();
    }

    /// The total number of items (sum of stacks) in the stacks.
    internal static int Total(IEnumerable<ItemDrop.ItemData> items)
    {
        int total = items.Sum(i => i.m_stack);
        ModLog.Verbose($"BoatSlots.Total: returns {total}");
        return total;
    }

    /// The items of every slot (0 boat, k + 1 stool k) as they are now: the shown view counts for its slot; while the
    /// mast overview is shown its items are spread over the slots the way closing it would (boat chest first).
    internal static List<List<ItemDrop.ItemData>> ReadAll(ZDO ship, IReadOnlyList<SlotSize> sizes)
    {
        int shown = ship.GetInt(ShownHash);
        List<ItemDrop.ItemData> visible = Read(ship.GetByteArray(ZDOVars.s_items));
        var slots = new List<List<ItemDrop.ItemData>>();
        for (int s = 0; s < sizes.Count; s++)
        {
            slots.Add(s == shown ? visible : Read(ship.GetByteArray(SlotHash(s))));
        }

        if (shown == ShowsMast)
        {
            slots = Layout(visible, sizes).Select(Read).ToList();
        }

        ModLog.Verbose($"BoatSlots.ReadAll: ship {ship.m_uid}, shown {shown}, returns {slots.Count} slots, " +
                       $"{Total(slots.SelectMany(i => i))} items");
        return slots;
    }

    /// The slots the boat chest does not show right now (their items are only in the slot keys), with their size.
    internal static List<(int Slot, byte[] Bytes, SlotSize Size)> Hidden(ZDO ship, IReadOnlyList<SlotSize> sizes)
    {
        int shown = ship.GetInt(ShownHash);
        var hidden = new List<(int, byte[], SlotSize)>();
        for (int s = 0; s < sizes.Count && shown != ShowsMast; s++)
        {
            byte[] bytes = s == shown ? null : ship.GetByteArray(SlotHash(s));
            if (bytes != null && Read(bytes).Count > 0)
            {
                hidden.Add((s, bytes, sizes[s]));
            }
        }

        ModLog.Verbose($"BoatSlots.Hidden: ship {ship.m_uid}, shown {shown}, returns {hidden.Count} slots with items");
        return hidden;
    }

    /// Writes every slot back (the server takes the ship ZDO first): the shown view goes into the boat chest in its
    /// width, the others into their keys; while the mast overview is shown everything goes into the boat chest.
    internal static void WriteAll(ZDO ship, IReadOnlyList<SlotSize> sizes, IReadOnlyList<List<ItemDrop.ItemData>> slots)
    {
        int shown = ship.GetInt(ShownHash);
        SlotSize[] view = new[] { sizes[0] };
        ship.SetOwner(ZDOMan.GetSessionID());
        for (int s = 0; s < sizes.Count; s++)
        {
            bool inView = shown == ShowsMast || shown == s;
            ship.Set(SlotHash(s), Layout(inView ? new List<ItemDrop.ItemData>() : slots[s], new[] { sizes[s] })[0]);
        }

        List<ItemDrop.ItemData> visible = shown == ShowsMast ? slots.SelectMany(i => i).ToList() : slots[shown];
        ship.Set(ZDOVars.s_items, Layout(visible, view)[0]);
        ModLog.Verbose(
            $"BoatSlots.WriteAll: ship {ship.m_uid}, shown {shown}, {Total(slots.SelectMany(i => i))} items");
    }
}
