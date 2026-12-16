// OverflowTestHooks.cs - DrakesTestLab hooks that show what a vanilla chest does with items outside its grid.

using System.Linq;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Hooks for the overflow tests (decision D-007). A console client runs the same Container / Inventory code as this
///     game, so what a vanilla wood chest does here with items outside its 5x2 grid is what a console player gets. The
///     hooks write and read the REAL chest (its ZDO and its Container) and copy no game rule.
/// </summary>
internal static class OverflowTestHooks
{
    private const int WideWidth = 8;
    private const int WideHeight = 5;

    /// Item prefabs written into the chest: Wood is inside the grid, Flint and Coal are beyond its width 5, Stone is
    /// beyond its height 2 (the game adds rows for those), Resin is inside.
    private static readonly string[] Prefabs = { "Wood", "Resin", "Flint", "Coal", "Stone" };

    private static readonly Vector2i[] Positions =
    {
        new(0, 0), new(1, 0), new(6, 0), new(7, 1), new(2, 3)
    };

    /// Writes the five items into the chest's ZDO the way a bigger chest would have saved them.
    [TestHook("BoatStoolChests.overflow.fill")]
    private static string Fill(GameObject chest)
    {
        ModLog.Verbose($"OverflowTestHooks.Fill: chest={Name(chest)}");
        if (!TryGet(chest, out Container container, out ZNetView view))
        {
            return "FAIL: no chest container";
        }

        view.ClaimOwnership();
        Inventory wide = new("overflow-write", null, WideWidth, WideHeight);
        for (int i = 0; i < Prefabs.Length; i++)
        {
            wide.AddItem(Prefabs[i], 1, 1, 0, 0L, string.Empty, Positions[i], false);
        }

        ZPackage package = new();
        wide.Save(package);
        view.GetZDO().Set(ZDOVars.s_items, package.GetArray());
        string result = $"wrote {wide.NrOfItems()} items, chest grid {container.m_width}x{container.m_height}";
        ModLog.Verbose($"OverflowTestHooks.Fill: {result} - owner={view.IsOwner()}");
        return result;
    }

    /// What the chest's own inventory holds now: "5 items, grid 5x4" (the game grows the height for rows below).
    [TestHook("BoatStoolChests.overflow.loaded")]
    private static string Loaded(GameObject chest)
    {
        if (!TryGet(chest, out Container container, out _))
        {
            return "FAIL: no chest container";
        }

        Inventory inventory = container.GetInventory();
        string result = inventory == null
            ? "FAIL: chest inventory not created"
            : $"{inventory.NrOfItems()} items, grid {inventory.GetWidth()}x{inventory.GetHeight()}";
        ModLog.Verbose($"OverflowTestHooks.Loaded: {result}");
        return result;
    }

    /// How many items the saved ZDO data holds (read back through the game's own Inventory.Load): "5 items".
    [TestHook("BoatStoolChests.overflow.zdoItems")]
    private static string ZdoItems(GameObject chest)
    {
        if (!TryGet(chest, out _, out ZNetView view))
        {
            return "FAIL: no chest container";
        }

        byte[] bytes = view.GetZDO().GetByteArray(ZDOVars.s_items);
        Inventory read = new("overflow-read", null, WideWidth, WideHeight);
        if (bytes != null)
        {
            read.Load(new ZPackage(bytes));
        }

        string result = $"{read.NrOfItems()} items";
        ModLog.Verbose($"OverflowTestHooks.ZdoItems: {result} - bytes={bytes?.Length ?? 0}");
        return result;
    }

    /// Removes one visible item through the chest's inventory: the game's own change handler then saves the chest.
    [TestHook("BoatStoolChests.overflow.removeOne")]
    private static string RemoveOne(GameObject chest, string prefab)
    {
        if (!TryGet(chest, out Container container, out _))
        {
            return "FAIL: no chest container";
        }

        Inventory inventory = container.GetInventory();
        ItemDrop.ItemData item = inventory.GetAllItems()
            .FirstOrDefault(i => i.m_dropPrefab != null && i.m_dropPrefab.name == prefab);
        if (item == null)
        {
            ModLog.Verbose($"OverflowTestHooks.RemoveOne: {prefab} not in the chest");
            return $"FAIL: {prefab} not in the chest";
        }

        bool removed = inventory.RemoveItem(item);
        ModLog.Verbose($"OverflowTestHooks.RemoveOne: prefab={prefab}, removed={removed}");
        return removed ? $"removed {prefab}" : $"FAIL: could not remove {prefab}";
    }

    /// The same call the Take All button makes (Container.TakeAll: request, owner answer, MoveAll into the player).
    [TestHook("BoatStoolChests.overflow.takeAll")]
    private static string TakeAll(GameObject chest)
    {
        if (!TryGet(chest, out Container container, out _) || Player.m_localPlayer == null)
        {
            return "FAIL: no chest container or no player";
        }

        bool asked = container.TakeAll(Player.m_localPlayer);
        ModLog.Verbose($"OverflowTestHooks.TakeAll: asked={asked}");
        return asked ? "asked" : "FAIL: take all refused";
    }

    private static bool TryGet(GameObject chest, out Container container, out ZNetView view)
    {
        container = chest != null ? chest.GetComponent<Container>() : null;
        view = chest != null ? chest.GetComponent<ZNetView>() : null;
        bool found = container != null && view != null && view.GetZDO() != null;
        if (!found)
        {
            ModLog.Verbose($"OverflowTestHooks.TryGet: no usable chest - chest={Name(chest)}");
        }

        return found;
    }

    private static string Name(GameObject chest)
    {
        return chest != null ? chest.name : "<none>";
    }
}
