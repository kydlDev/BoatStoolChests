using System;
using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using BoatStoolChests.Integrations.Valheim;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

// WindowTestHooks.cs - DrakesTestLab hooks for the stool windows (D-027 stages B and C).

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Hooks for the chest window: press Shift+E on a stool or the mast like a player does, read what the window shows,
///     change it, and let a second player (a pretended peer that talks to the server's code directly) hold chests.
/// </summary>
internal static class WindowTestHooks
{
    /// Starts a window test clean: no window, no pretended player, no lock, no forced view: "reset".
    [TestHook("BoatStoolChests.window.reset")]
    private static string Reset()
    {
        LocalChestWindow.Close();
        if (InventoryGui.instance != null && InventoryGui.IsVisible())
        {
            InventoryGui.instance.Hide();
        }

        StoolWindowServer.Pretended.Clear();
        StoolWindowServer.ResetForWorld();
        VanillaChestViews.ClearForced();
        ModLog.Verbose("WindowTestHooks.Reset: returns reset");
        return "reset";
    }

    /// Shift+E on stool number index (stable order) or the mast: "interact True, window requested".
    [TestHook("BoatStoolChests.window.interact")]
    private static string Interact(GameObject ship, string kind, int index)
    {
        Chair chair = Find(ship, kind, index);
        string result = "FAIL: no chair or player";
        Player player = Player.m_localPlayer;
        if (chair != null && player != null)
        {
            if (player.IsAttached())
            {
                player.AttachStop();
            }

            Transform seat = chair.m_attachPoint != null ? chair.m_attachPoint : chair.transform;
            player.transform.position = seat.position + Vector3.up * 0.3f;
            bool used = StoolWindowClient.TryStart(chair, false);
            result = $"interact {used}, attached {player.IsAttached()}";
        }

        ModLog.Verbose($"WindowTestHooks.Interact: kind {kind}, index {index}, returns {result}");
        return result;
    }

    /// Plain E on a stool (sits down, no window): "interact True, attached True".
    [TestHook("BoatStoolChests.window.sit")]
    private static string Sit(GameObject ship, string kind, int index)
    {
        Chair chair = Find(ship, kind, index);
        string result = "FAIL: no chair or player";
        Player player = Player.m_localPlayer;
        if (chair != null && player != null)
        {
            if (player.IsAttached())
            {
                player.AttachStop();
            }

            Transform seat = chair.m_attachPoint != null ? chair.m_attachPoint : chair.transform;
            player.transform.position = seat.position + Vector3.up * 0.3f;
            bool used = chair.Interact(player, false, false);
            result = $"interact {used}, attached {player.IsAttached()}";
        }

        ModLog.Verbose($"WindowTestHooks.Sit: returns {result}");
        return result;
    }

    /// The hover text of the chair: its text.
    [TestHook("BoatStoolChests.window.hover")]
    private static string Hover(GameObject ship, string kind, int index)
    {
        Chair chair = Find(ship, kind, index);
        string result = chair != null ? chair.GetHoverText().Replace("\n", " / ") : "FAIL: no chair";
        ModLog.Verbose($"WindowTestHooks.Hover: returns {result}");
        return result;
    }

    /// "open True, slots 1, shown 1, saves 0, updates 0, refusal '-', block0 Wood 7 | block1 -".
    [TestHook("BoatStoolChests.window.state")]
    private static string State()
    {
        var blocks = new List<string>();
        for (int i = 0; i < StoolWindowClient.Slots.Count && i < 4; i++)
        {
            blocks.Add($"block{i} {Describe(StoolWindowClient.BlockItems(i))}");
        }

        string refusal = StoolWindowClient.LastRefusal.Length == 0 ? "-" : StoolWindowClient.LastRefusal;
        string result = $"open {StoolWindowClient.IsOpen}, slots {StoolWindowClient.Slots.Count}, " +
                        $"first {(StoolWindowClient.Slots.Count > 0 ? StoolWindowClient.Slots[0] : -9)}, " +
                        $"shown {StoolWindowClient.Shown}, saves {StoolWindowClient.Sent}, " +
                        $"updates {StoolWindowClient.Updates}, refusal '{refusal}', {string.Join(" | ", blocks)}";
        ModLog.Verbose($"WindowTestHooks.State: returns {result}");
        return result;
    }

    /// Puts count of prefab into the first free cell of block index of the open window (a drop by the player).
    [TestHook("BoatStoolChests.window.add")]
    private static string Add(string prefab, int count, int block)
    {
        string result = "FAIL: no window";
        Vector2i cell = StoolWindowClient.FreeCell(block);
        if (LocalChestWindow.Chest != null && cell.x >= 0)
        {
            GameObject drop = ZNetScene.instance.GetPrefab(prefab);
            ItemDrop.ItemData item = drop.GetComponent<ItemDrop>().m_itemData.Clone();
            item.m_dropPrefab = drop;
            item.m_stack = count;
            bool added = LocalChestWindow.Chest.GetInventory().AddItem(item, cell);
            result = added ? $"added {count} {prefab} at {cell.x},{cell.y}" : "FAIL: not added";
        }

        ModLog.Verbose($"WindowTestHooks.Add: returns {result}");
        return result;
    }

    /// Whether the game's container window is open: "container open True".
    [TestHook("BoatStoolChests.window.containerOpen")]
    private static string ContainerOpen()
    {
        bool open = InventoryGui.instance != null && InventoryGui.instance.IsContainerOpen();
        Container current = open
            ? AccessTools.Field(typeof(InventoryGui), "m_currentContainer")
                ?.GetValue(InventoryGui.instance) as Container
            : null;
        string name = current != null ? current.name : "-";
        string kind = current != null && ReferenceEquals(current, LocalChestWindow.Chest) ? "mod window" : "vanilla";
        string result = $"container open {open}" + (open ? $" ({name}, {kind})" : string.Empty);
        ModLog.Verbose($"WindowTestHooks.ContainerOpen: returns {result}");
        return result;
    }

    /// The server's locks of the ship: "windows 1, slot0 -, slot1 901, slot2 -".
    [TestHook("BoatStoolChests.window.locks")]
    private static string Locks(GameObject ship)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        ShipLayout layout = zdo != null ? VanillaChestViews.LayoutOf(zdo) : null;
        string result = "FAIL: no ship";
        if (layout != null)
        {
            IEnumerable<string> held = Enumerable.Range(0, layout.Sizes.Count).Select(s =>
            {
                long holder = StoolWindowServer.Locks.HolderOf(zdo.m_uid.ToString(), s);
                return $"slot{s} {(holder == LockBook.NoHolder ? "-" : holder.ToString())}";
            });
            result = $"windows {StoolWindowServer.OpenWindows}, {string.Join(", ", held.Take(4))}, " +
                     $"held {held.Count(h => !h.EndsWith(" -"))}";
        }

        ModLog.Verbose($"WindowTestHooks.Locks: returns {result}");
        return result;
    }

    /// A pretended player asks the server to open view (slot or -1): what the server answered.
    [TestHook("BoatStoolChests.window.peer.open")]
    private static string PeerOpen(GameObject ship, int view, int peer)
    {
        string result = "FAIL: no ship";
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        if (zdo != null)
        {
            StoolWindowServer.Pretended.Add(peer);
            result = StoolWindowServer.Open(peer, zdo.m_uid, view).Describe();
        }

        ModLog.Verbose($"WindowTestHooks.PeerOpen: returns {result}");
        return result;
    }

    /// A pretended player saves count of prefab as the whole content of chest slot: "saved True".
    [TestHook("BoatStoolChests.window.peer.save")]
    private static string PeerSave(GameObject ship, int slot, string prefab, int count, int peer)
    {
        string result = "FAIL: no ship";
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        if (zdo != null)
        {
            var inventory = new Inventory("peer", null, 5, 2);
            inventory.AddItem(ZNetScene.instance.GetPrefab(prefab), count);
            var package = new ZPackage();
            inventory.Save(package);
            result = $"saved {StoolWindowServer.Save(peer, zdo.m_uid, slot, package.GetArray())}";
        }

        ModLog.Verbose($"WindowTestHooks.PeerSave: returns {result}");
        return result;
    }

    /// Is there solid ground where a boat would be spawned this far in front of the player? A zone that is not loaded
    /// yet has no collider and the boat falls through it: "ground ok" or "no ground (...)".
    [TestHook("BoatStoolChests.boat.groundAhead")]
    private static string GroundAhead(float distance)
    {
        Player player = Player.m_localPlayer;
        string result = "FAIL: no player";
        if (player != null)
        {
            Vector3 spot = player.transform.position + player.transform.forward * distance;
            bool loaded = ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(spot);
            bool hit = Physics.Raycast(spot + Vector3.up * 40f, Vector3.down, out RaycastHit info, 120f, ~0,
                QueryTriggerInteraction.Ignore);
            float rise = hit ? info.point.y - player.transform.position.y : 0f;
            bool near = hit && Mathf.Abs(rise) < 8f;
            result = loaded && near
                ? "ground ok"
                : FormattableString.Invariant($"no ground (zone loaded {loaded}, hit {hit}, rise {rise:0.0} m)");
        }

        ModLog.Every("WindowTestHooks.GroundAhead", 1f, $"distance {distance}, returns {result}");
        return result;
    }

    /// A pretended player saves a stack that sits in the bottom row of a bigger grid, outside the chest's cells: the
    /// server must refuse it ("saved False").
    [TestHook("BoatStoolChests.window.peer.saveFar")]
    private static string PeerSaveFar(GameObject ship, int slot, int peer)
    {
        string result = "FAIL: no ship";
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        if (zdo != null)
        {
            // one row below the chest, whatever size a mod gave it
            ShipLayout layout = VanillaChestViews.LayoutOf(zdo);
            int rows = layout.Sizes[slot == zdo.GetInt(BoatSlots.ShownHash) ? 0 : slot].Height;
            var inventory = new Inventory("peer", null, 8, rows + 1);
            GameObject coal = ZNetScene.instance.GetPrefab("Coal");
            ItemDrop.ItemData item = coal.GetComponent<ItemDrop>().m_itemData.Clone();
            item.m_dropPrefab = coal;
            item.m_stack = 3;
            inventory.AddItem(item, new Vector2i(0, rows));
            var package = new ZPackage();
            inventory.Save(package);
            result = $"saved {StoolWindowServer.Save(peer, zdo.m_uid, slot, package.GetArray())}";
        }

        ModLog.Verbose($"WindowTestHooks.PeerSaveFar: returns {result}");
        return result;
    }

    /// A pretended player closes its window: "closed".
    [TestHook("BoatStoolChests.window.peer.close")]
    private static string PeerClose(GameObject ship, int peer)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        if (zdo != null)
        {
            StoolWindowServer.Close(peer, zdo.m_uid);
        }

        ModLog.Verbose($"WindowTestHooks.PeerClose: peer {peer}");
        return "closed";
    }

    /// No pretended player any more (a test that used them ends with this): "peers gone".
    [TestHook("BoatStoolChests.window.peer.reset")]
    private static string PeerReset()
    {
        StoolWindowServer.Pretended.Clear();
        ModLog.Verbose("WindowTestHooks.PeerReset: returns peers gone");
        return "peers gone";
    }

    /// The boat chest shows chest view (0 boat, k + 1 stool k) the way a swap does: "shown 1".
    [TestHook("BoatStoolChests.window.srvShow")]
    private static string ServerShow(GameObject ship, int view)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        ShipLayout layout = zdo != null ? VanillaChestViews.LayoutOf(zdo) : null;
        string result = "FAIL: no ship";
        if (layout != null)
        {
            bool swapped = VanillaChestViews.Swap(zdo, layout, zdo.GetInt(BoatSlots.ShownHash), view);
            result = $"swapped {swapped}, shown {zdo.GetInt(BoatSlots.ShownHash)}";
        }

        ModLog.Verbose($"WindowTestHooks.ServerShow: returns {result}");
        return result;
    }

    /// Adds count of prefab to what the boat chest shows without any window (a crafting mod's change): "added".
    [TestHook("BoatStoolChests.window.srvAdd")]
    private static string ServerAdd(GameObject ship, string prefab, int count)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        string result = "FAIL: no ship";
        if (zdo != null)
        {
            var inventory = new Inventory("srv", null, 8, 8);
            inventory.Load(new ZPackage(zdo.GetByteArray(ZDOVars.s_items)));
            inventory.AddItem(ZNetScene.instance.GetPrefab(prefab), count);
            var package = new ZPackage();
            inventory.Save(package);
            zdo.SetOwner(ZDOMan.GetSessionID());
            zdo.Set(ZDOVars.s_items, package.GetArray());
            result = "added";
        }

        ModLog.Verbose($"WindowTestHooks.ServerAdd: returns {result}");
        return result;
    }

    /// Marks the boat chest as used by another player (a vanilla player's open chest) or free: "in use 1".
    [TestHook("BoatStoolChests.window.srvUse")]
    private static string ServerUse(GameObject ship, int inUse)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        string result = "FAIL: no ship";
        if (zdo != null)
        {
            zdo.SetOwner(ZDOMan.GetSessionID());
            zdo.Set(ZDOVars.s_inUse, inUse);
            result = $"in use {zdo.GetInt(ZDOVars.s_inUse)}";
        }

        ModLog.Verbose($"WindowTestHooks.ServerUse: returns {result}");
        return result;
    }

    internal static Chair Find(GameObject ship, string kind, int index)
    {
        Chair chair = null;
        if (ship != null)
        {
            List<Chair> pool = kind == "mast"
                ? ship.GetComponentsInChildren<Chair>(true).Where(c => c.m_name != BoatIdentity.StoolName).ToList()
                : BoatIdentity.GetStools(ship);
            chair = index >= 0 && index < pool.Count ? pool[index] : null;
        }

        ModLog.Verbose(
            $"WindowTestHooks.Find: kind {kind}, index {index}, returns {(chair != null ? chair.name : "none")}");
        return chair;
    }

    private static string Describe(IEnumerable<ItemDrop.ItemData> items)
    {
        var list = items.ToList();
        string text = list.Count == 0
            ? "-"
            : string.Join(" ", list.GroupBy(i => i.m_dropPrefab.name).OrderBy(g => g.Key)
                .Select(g => $"{g.Key} {g.Sum(i => i.m_stack)}"));
        ModLog.Verbose($"WindowTestHooks.Describe: returns {text}");
        return text;
    }
}
