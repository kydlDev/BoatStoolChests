// StowTestHooks.cs - DrakesTestLab hooks for the prototype "stow the chest while the ship sails, place it when still".

using System.Collections.Generic;
using System.Linq;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Hooks for the stow prototype (decisions D-014 / D-015). They use the REAL game objects: a Karve, a vanilla wood
///     chest, its ZDO and ZNetScene. The prototype proves that destroying a chest and creating a new one at a stool
///     keeps the items, because a client without the mod only sees create and destroy.
/// </summary>
internal static class StowTestHooks
{
    private const string ChestPrefab = "piece_chest_wood";
    private const string StoolName = "$piece_stool";
    private const float NearStool = 1.0f;

    /// The saved item data of the chest that was stowed (what the journal will hold later).
    private static byte[] _stowed;

    /// Writes three items inside the chest grid into its ZDO: "wrote 3 items".
    [TestHook("BoatStoolChests.stow.fill")]
    private static string Fill(GameObject chest)
    {
        if (!TryGetChest(chest, out ZNetView view))
        {
            return "FAIL: no chest";
        }

        view.ClaimOwnership();
        Inventory inventory = new("stow-write", null, 5, 2);
        inventory.AddItem("Wood", 20, 1, 0, 0L, string.Empty, new Vector2i(0, 0), false);
        inventory.AddItem("Resin", 5, 1, 0, 0L, string.Empty, new Vector2i(2, 0), false);
        inventory.AddItem("Stone", 7, 1, 0, 0L, string.Empty, new Vector2i(4, 1), false);
        ZPackage package = new();
        inventory.Save(package);
        view.GetZDO().Set(ZDOVars.s_items, package.GetArray());
        string result = $"wrote {inventory.NrOfItems()} items";
        ModLog.Verbose($"StowTestHooks.Fill: {result}");
        return result;
    }

    /// How many stools the ship has: "stools 3".
    [TestHook("BoatStoolChests.stow.stools")]
    private static string Stools(GameObject ship)
    {
        List<Chair> stools = FindStools(ship);
        ModLog.Verbose($"StowTestHooks.Stools: ship={(ship != null ? ship.name : "<none>")}, count={stools.Count}");
        return $"stools {stools.Count}";
    }

    /// Keeps the chest's saved item data and destroys the chest: "stowed 3 items".
    [TestHook("BoatStoolChests.stow.stow")]
    private static string Stow(GameObject chest)
    {
        if (!TryGetChest(chest, out ZNetView view))
        {
            return "FAIL: no chest";
        }

        _stowed = view.GetZDO().GetByteArray(ZDOVars.s_items);
        if (_stowed == null)
        {
            return "FAIL: chest has no saved items";
        }

        Inventory read = new("stow-read", null, 5, 2);
        read.Load(new ZPackage(_stowed));
        int count = read.NrOfItems();
        ZNetScene.instance.Destroy(chest);
        ModLog.Verbose($"StowTestHooks.Stow: stowed {count} items, bytes={_stowed.Length}");
        return $"stowed {count} items";
    }

    /// Moves the ship by dx metres along x, the way a sailing ship would have moved on: "moved".
    [TestHook("BoatStoolChests.stow.moveShip")]
    private static string MoveShip(GameObject ship, float dx)
    {
        if (ship == null)
        {
            return "FAIL: no ship";
        }

        Vector3 target = ship.transform.position + new Vector3(dx, 0f, 0f);
        Rigidbody body = ship.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.position = target;
        }

        ship.transform.position = target;
        ModLog.Verbose($"StowTestHooks.MoveShip: ship now at {target}");
        return "moved";
    }

    /// Creates a new vanilla chest at the stool and gives it the stowed items: "placed at stool 0".
    [TestHook("BoatStoolChests.stow.place")]
    private static string Place(GameObject ship, int stoolIndex)
    {
        List<Chair> stools = FindStools(ship);
        if (_stowed == null || stoolIndex < 0 || stoolIndex >= stools.Count)
        {
            return $"FAIL: nothing stowed or no stool {stoolIndex} (stools {stools.Count})";
        }

        GameObject prefab = ZNetScene.instance.GetPrefab(ChestPrefab);
        if (prefab == null)
        {
            return $"FAIL: no prefab {ChestPrefab}";
        }

        Transform stool = stools[stoolIndex].transform;
        GameObject created = Object.Instantiate(prefab, stool.position + Vector3.up * 0.1f, stool.rotation);
        ZNetView view = created.GetComponent<ZNetView>();
        view.GetZDO().Set(ZDOVars.s_items, _stowed);
        ModLog.Verbose($"StowTestHooks.Place: chest created at stool {stoolIndex} {stool.position}");
        return $"placed at stool {stoolIndex}";
    }

    /// The chests within one metre of a stool: "1 chests near stool 0, 3 items" (what the new chest loaded).
    [TestHook("BoatStoolChests.stow.chestsNearStool")]
    private static string ChestsNearStool(GameObject ship, int stoolIndex)
    {
        List<Chair> stools = FindStools(ship);
        if (stoolIndex < 0 || stoolIndex >= stools.Count)
        {
            return $"FAIL: no stool {stoolIndex}";
        }

        Vector3 at = stools[stoolIndex].transform.position;
        Container[] near = Object.FindObjectsByType<Container>(FindObjectsSortMode.None)
            .Where(c => c.name.StartsWith(ChestPrefab) && Vector3.Distance(c.transform.position, at) < NearStool)
            .ToArray();
        int items = near.Length > 0 && near[0].GetInventory() != null ? near[0].GetInventory().NrOfItems() : 0;
        string result = $"{near.Length} chests near stool {stoolIndex}, {items} items";
        ModLog.Verbose($"StowTestHooks.ChestsNearStool: {result}");
        return result;
    }

    private static List<Chair> FindStools(GameObject ship)
    {
        return ship == null
            ? new List<Chair>()
            : ship.GetComponentsInChildren<Chair>(true).Where(c => c.m_name == StoolName).ToList();
    }

    private static bool TryGetChest(GameObject chest, out ZNetView view)
    {
        view = chest != null ? chest.GetComponent<ZNetView>() : null;
        return view != null && view.GetZDO() != null && chest.GetComponent<Container>() != null;
    }
}
