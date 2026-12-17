// LocalWindowTestHooks.cs - DrakesTestLab hooks for stage A of D-027: the chest window that exists only on this PC.

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Integrations.Valheim;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Probe hooks for LocalChestWindow: open it with 7 Wood, change it the way a player's drag does (inventory
///     change), read what the change callback saw, check that the network never knew the window, close it.
/// </summary>
internal static class LocalWindowTestHooks
{
    private const int WindowWidth = 5;
    private const int WindowHeight = 2;
    private static int _changes;
    private static int _closes;
    private static byte[] _lastBytes = new byte[0];
    private static bool _listening;

    /// Opens a 5x2 window with 7 Wood: "shown True".
    [TestHook("BoatStoolChests.local.open")]
    private static string Open()
    {
        Listen();
        _changes = 0;
        _closes = 0;
        // seeded in an inventory of the window's size: a new item goes to the bottom row, and the container grows its
        // height to the lowest saved row (Container.UpdateRows)
        var inventory = new Inventory("seed", null, WindowWidth, WindowHeight);
        inventory.AddItem(ZNetScene.instance.GetPrefab("Wood"), 7);
        var package = new ZPackage();
        inventory.Save(package);
        bool shown = LocalChestWindow.Open("Stool chest", WindowWidth, WindowHeight, package.GetArray());
        string result = $"shown {shown}";
        ModLog.Verbose($"LocalWindowTestHooks.Open: returns {result}");
        return result;
    }

    /// Adds count of prefab to the open window (what a drop from the player inventory does): "added 2 Stone".
    [TestHook("BoatStoolChests.local.add")]
    private static string Add(string prefab, int count)
    {
        bool added = LocalChestWindow.Chest != null &&
                     LocalChestWindow.Chest.GetInventory().AddItem(ZNetScene.instance.GetPrefab(prefab), count);
        string result = added ? $"added {count} {prefab}" : "FAIL: no window";
        ModLog.Verbose($"LocalWindowTestHooks.Add: returns {result}");
        return result;
    }

    /// "open True, window Stone 2 Wood 7, changes 1, callback Stone 2 Wood 7, networked False, closes 0".
    [TestHook("BoatStoolChests.local.state")]
    private static string State()
    {
        Container chest = LocalChestWindow.Chest;
        ZDO zdo = chest != null ? chest.GetComponent<ZNetView>()?.GetZDO() : null;
        bool networked = zdo != null && ZDOMan.instance.GetZDO(zdo.m_uid) != null;
        bool open = InventoryGui.instance != null && InventoryGui.instance.IsContainerOpen() &&
                    chest != null;
        string window = chest != null ? Describe(chest.GetInventory().GetAllItems()) : "-";
        string seen = Describe(BoatSlots.Read(_lastBytes));
        string result = $"open {open}, window {window}, changes {_changes}, callback {seen}, " +
                        $"networked {networked}, closes {_closes}";
        ModLog.Verbose($"LocalWindowTestHooks.State: returns {result}");
        return result;
    }

    /// Closes the inventory the way Esc does: "closed".
    [TestHook("BoatStoolChests.local.close")]
    private static string Close()
    {
        if (InventoryGui.instance != null)
        {
            InventoryGui.instance.Hide();
        }

        ModLog.Verbose("LocalWindowTestHooks.Close: returns closed");
        return "closed";
    }

    /// "window gone True" when the window's object was removed after closing.
    [TestHook("BoatStoolChests.local.gone")]
    private static string Gone()
    {
        bool gone = LocalChestWindow.Chest == null &&
                    GameObject.Find("BoatStoolChests.LocalChest") == null;
        string result = $"window gone {gone}, closes {_closes}";
        ModLog.Verbose($"LocalWindowTestHooks.Gone: returns {result}");
        return result;
    }

    private static void Listen()
    {
        if (!_listening)
        {
            _listening = true;
            LocalChestWindow.Changed += bytes =>
            {
                _changes++;
                _lastBytes = bytes;
            };
            LocalChestWindow.Closed += () => _closes++;
        }

        ModLog.Verbose($"LocalWindowTestHooks.Listen: listening {_listening}");
    }

    private static string Describe(IEnumerable<ItemDrop.ItemData> items)
    {
        var list = items.ToList();
        string text = list.Count == 0
            ? "-"
            : string.Join(" ", list.GroupBy(i => i.m_dropPrefab.name)
                .OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Sum(i => i.m_stack)}"));
        ModLog.Verbose($"LocalWindowTestHooks.Describe: returns {text}");
        return text;
    }

    /// What the game's container grid draws right now: "grid 5x2, cells 10, icons 2, container Stool chest".
    [TestHook("BoatStoolChests.local.grid")]
    private static string Grid()
    {
        var grid = (InventoryGrid)AccessTools.Field(typeof(InventoryGui), "m_containerGrid")
            .GetValue(InventoryGui.instance);
        var elements = (List<InventoryElement>)AccessTools.Field(typeof(InventoryGrid), "m_elements")
            .GetValue(grid);
        int icons = elements.Count(e => e.m_icon != null && e.m_icon.enabled && e.m_icon.sprite != null);
        Inventory inventory = grid.GetInventory();
        string result =
            $"grid {inventory?.GetWidth()}x{inventory?.GetHeight()}, cells {elements.Count}, icons {icons}, " +
            $"active {grid.gameObject.activeInHierarchy}";
        ModLog.Verbose($"LocalWindowTestHooks.Grid: returns {result}");
        return result;
    }
}
