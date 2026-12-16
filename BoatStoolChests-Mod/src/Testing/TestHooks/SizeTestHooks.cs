// SizeTestHooks.cs - DrakesTestLab hooks for the stool chest size (T-020, D-016).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>Hooks that ask the real ships for the chest size and create a real chest with a saved size.</summary>
internal static class SizeTestHooks
{
    private const string ChestPrefab = "piece_chest_wood";

    /// The size the stool chests of the ship get: "5x2".
    [TestHook("BoatStoolChests.size.forShip")]
    private static string ForShip(GameObject ship)
    {
        Vector2i size = StoolChestSize.ForShip(ship);
        return $"{size.x}x{size.y}";
    }

    /// The width and height of the ship's own chest: "6x3".
    [TestHook("BoatStoolChests.size.boatChest")]
    private static string BoatChest(GameObject ship)
    {
        Vector2i size = StoolChestSize.ReadBoatChest(ship);
        return $"{size.x}x{size.y}";
    }

    /// Creates a chest at the ship's first stool the way the feature will: a new ZDO that already carries the ship's
    /// size and one item in the last column and row, then the game builds the object: "created".
    [TestHook("BoatStoolChests.size.createChest")]
    private static string CreateChest(GameObject ship)
    {
        GameObject prefab = ZNetScene.instance.GetPrefab(ChestPrefab);
        List<Chair> stools = BoatIdentity.GetStools(ship);
        if (prefab == null || stools.Count == 0)
        {
            return "FAIL: no prefab or no stool";
        }

        Vector2i size = StoolChestSize.ForShip(ship);
        Transform stool = stools[0].transform;
        ZDO zdo = ZDOMan.instance.CreateNewZDO(stool.position + Vector3.up * 0.1f, prefab.name.GetStableHashCode());
        zdo.SetPrefab(prefab.name.GetStableHashCode());
        zdo.SetRotation(stool.rotation);
        zdo.Persistent = true;
        StoolChestSize.Write(zdo, size);
        Inventory inventory = new("size-write", null, size.x, size.y);
        inventory.AddItem("Wood", 11, 1, 0, 0L, string.Empty, new Vector2i(size.x - 1, size.y - 1), false);
        ZPackage package = new();
        inventory.Save(package);
        zdo.Set(ZDOVars.s_items, package.GetArray());
        ModLog.Verbose($"SizeTestHooks.CreateChest: ZDO {zdo.m_uid} with size {size}, item in the last cell");
        return "created";
    }

    /// The chest near the ship's first stool: "grid 8x4, 1 items, wood at last cell", or "no chest".
    [TestHook("BoatStoolChests.size.chestNearFirstStool")]
    private static string ChestNearFirstStool(GameObject ship)
    {
        List<Chair> stools = BoatIdentity.GetStools(ship);
        if (stools.Count == 0)
        {
            return "FAIL: no stool";
        }

        Vector3 at = stools[0].transform.position;
        Container chest = Object.FindObjectsByType<Container>(FindObjectsSortMode.None).FirstOrDefault(c =>
            c.name.StartsWith(ChestPrefab) && Vector3.Distance(c.transform.position, at) < 1f);
        Inventory inventory = chest != null ? chest.GetInventory() : null;
        if (inventory == null)
        {
            return "no chest";
        }

        ItemDrop.ItemData wood = inventory.GetItemAt(inventory.GetWidth() - 1, inventory.GetHeight() - 1);
        string result = $"grid {inventory.GetWidth()}x{inventory.GetHeight()}, {inventory.NrOfItems()} items, " +
                        $"wood at last cell {wood != null}";
        ModLog.Verbose($"SizeTestHooks.ChestNearFirstStool: {result}");
        return result;
    }
}
