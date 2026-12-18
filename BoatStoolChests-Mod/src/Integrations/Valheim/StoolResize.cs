// StoolResize.cs - the stool chests get smaller (Stool Chest Size Follows Boat Chest switched off): ask, then crates.

using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using BoatStoolChests.Configuration;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     Decision D-040 (user, 2026-12-18): switching [General] Stool Chest Size Follows Boat Chest off makes the stool
///     chests smaller. When a chest holds more stacks than the smaller size has cells, the player is asked first; on
///     yes the stacks beyond the last cell go into cargo crates that float where the boat is (never deleted), on no the
///     setting goes back. The host or single player is asked with the exact count. On a server the admin who changes
///     the setting is asked (without a count, the client has no chests); the dedicated server applies the synced value.
/// </summary>
internal static class StoolResize
{
    private static bool _quiet;
    private static bool _last = true;

    /// An admin on a server changed the setting: the server holds the chests and applies it, the admin confirms.
    private static void AskAdmin()
    {
        UnifiedPopup.Push(new YesNoPopup(Loc.T("boatstoolchests_resize_title"), Loc.T("boatstoolchests_resize_admin"),
            UnifiedPopup.Pop, () =>
            {
                UnifiedPopup.Pop();
                Revert();
            }, false));
        ModLog.Verbose($"StoolResize.AskAdmin: asked, last value {_last}");
    }

    /// Reacts to a changed setting: only Stool Chest Size Follows Boat Chest matters here.
    internal static void OnSettingChanged(ConfigEntryBase changed)
    {
        bool mine = !_quiet && changed != null && changed == ModSettings.StoolSizeFollows;
        if (mine)
        {
            VanillaChestViews.ResetLayouts();
            bool now = ModSettings.StoolSizeFollows.Value;
            bool shrinks = _last && !now; // an echo of the same value (the server syncing it back) asks nothing
            _last = now;
            bool world = ZNet.instance != null && ZNet.instance.IsServer() && ZDOMan.instance != null;
            if (world)
            {
                Decide();
            }
            else if (shrinks && ZNet.instance != null && ZNet.instance.LocalPlayerIsAdminOrHost())
            {
                AskAdmin();
            }
        }

        ModLog.Verbose($"StoolResize.OnSettingChanged: {changed?.Definition.Key}, handled {mine}, last {_last}");
    }

    /// The stacks every stool chest holds beyond its cells now: (ship, slot, the stacks).
    internal static List<(ZDO Ship, int Slot, List<ItemDrop.ItemData> Stacks)> Overflowing()
    {
        var found = new List<(ZDO, int, List<ItemDrop.ItemData>)>();
        foreach (ZDO ship in BoatHistory.Ships())
        {
            ShipLayout layout = VanillaChestViews.LayoutOf(ship);
            List<List<ItemDrop.ItemData>> slots = BoatSlots.ReadAll(ship, layout.Sizes);
            for (int slot = 1; slot < slots.Count; slot++)
            {
                List<ItemDrop.ItemData> beyond = Split(slots[slot], layout.Sizes[slot]).Overflow;
                if (beyond.Count > 0)
                {
                    found.Add((ship, slot, beyond));
                }
            }
        }

        ModLog.Verbose($"StoolResize.Overflowing: returns {found.Count} chests");
        return found;
    }

    /// The stacks that stay (laid out from the top left) and the stacks that have no cell in a chest this size.
    internal static (List<ItemDrop.ItemData> Kept, List<ItemDrop.ItemData> Overflow) Split(
        List<ItemDrop.ItemData> items, SlotSize size)
    {
        var kept = new List<ItemDrop.ItemData>();
        var overflow = new List<ItemDrop.ItemData>();
        List<RepackItem> repack = items.Select(BoatSlots.ToRepack).ToList();
        int width = System.Math.Max(1, size.Width);
        int room = System.Math.Max(1, System.Math.Max(items.Count, size.Cells));
        List<RepackPlace> laid = ChestRepack.Plan(repack, width, room);
        for (int i = 0; i < laid.Count; i++)
        {
            ItemDrop.ItemData copy = items[laid[i].Source].Clone();
            copy.m_stack = laid[i].Stack;
            copy.m_gridPos = new Vector2i(i % width, i / width);
            (i < size.Cells ? kept : overflow).Add(copy);
        }

        ModLog.Verbose($"StoolResize.Split: {items.Count} stacks, {size.Width}x{size.Height}, " +
                       $"returns {kept.Count} kept, {overflow.Count} over");
        return (kept, overflow);
    }

    private static void Decide()
    {
        List<(ZDO Ship, int Slot, List<ItemDrop.ItemData> Stacks)> over = Overflowing();
        int stacks = over.Sum(o => o.Stacks.Count);
        bool dedicated = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
        if (over.Count == 0)
        {
            ModLog.Info($"StoolResize: the stool chests changed size, {over.Count} chests over, every item has a cell");
        }
        else if (dedicated || !UnifiedPopup.IsAvailable())
        {
            ModLog.Warn($"StoolResize: the admin confirmed on the client, {stacks} stack(s) of {over.Count} " +
                        "chest(s) go into cargo crates");
            Apply(over);
        }
        else
        {
            Ask(over, stacks);
        }

        ModLog.Verbose($"StoolResize.Decide: {over.Count} chests over, {stacks} stacks");
    }

    private static void Ask(List<(ZDO Ship, int Slot, List<ItemDrop.ItemData> Stacks)> over, int stacks)
    {
        string text = Loc.T("boatstoolchests_resize_text").Replace("{stacks}", stacks.ToString())
            .Replace("{chests}", over.Count.ToString());
        UnifiedPopup.Push(new YesNoPopup(Loc.T("boatstoolchests_resize_title"), text,
            () =>
            {
                UnifiedPopup.Pop();
                Apply(over);
            },
            () =>
            {
                UnifiedPopup.Pop();
                Revert();
            }, false));
        ModLog.Verbose($"StoolResize.Ask: {over.Count} chests, {stacks} stacks");
    }

    private static void Revert()
    {
        _quiet = true;
        ModSettings.StoolSizeFollows.Value = true;
        _last = true;
        _quiet = false;
        VanillaChestViews.ResetLayouts();
        bool follows = ModSettings.StoolSizeFollows.Value;
        ModLog.Info($"StoolResize: declined, Stool Chest Size Follows Boat Chest is {follows}");
    }

    private static void Apply(List<(ZDO Ship, int Slot, List<ItemDrop.ItemData> Stacks)> over)
    {
        int crates = 0;
        foreach (IGrouping<ZDO, (ZDO Ship, int Slot, List<ItemDrop.ItemData> Stacks)> group in
                 over.GroupBy(o => o.Ship))
        {
            crates += Move(group.Key, group.Select(g => g.Slot).ToList());
        }

        ModLog.Info($"StoolResize: {over.Count} chest(s) made smaller, {crates} cargo crate(s) made");
    }

    private static int Move(ZDO ship, List<int> slotsOver)
    {
        ShipLayout layout = VanillaChestViews.LayoutOf(ship);
        List<List<ItemDrop.ItemData>> slots = BoatSlots.ReadAll(ship, layout.Sizes);
        var inventories = new List<(byte[] Bytes, int Width, int Height)>();
        foreach (int slot in slotsOver)
        {
            (List<ItemDrop.ItemData> kept, List<ItemDrop.ItemData> overflow) = Split(slots[slot], layout.Sizes[slot]);
            slots[slot] = kept;
            int rows = (overflow.Count + 7) / 8;
            inventories.Add((BoatSlots.Layout(overflow, new[] { new SlotSize(8, rows) })[0], 8, rows));
        }

        BoatSlots.WriteAll(ship, layout.Sizes, slots);
        BoatLedger.Confirm(ship, slotsOver);
        int crates = CrateDropper.Drop(ship.GetPosition(), inventories);
        ModLog.Verbose($"StoolResize.Move: ship {ship.m_uid}, {slotsOver.Count} chests, returns {crates} crates");
        return crates;
    }
}
