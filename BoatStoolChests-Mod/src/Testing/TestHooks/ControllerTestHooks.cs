// ControllerTestHooks.cs - DrakesTestLab hooks for the stool chest controller (T-008).

using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using BoatStoolChests.Features.StoolChests.Infrastructure;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>Hooks that look at the real chests the controller placed and drive them like a player would.</summary>
internal static class ControllerTestHooks
{
    private const float Reach = 15f;

    /// The stool chests of the ship near it right now: "3 chests, 3 items".
    [TestHook("BoatStoolChests.ctrl.chestsNear")]
    private static string ChestsNear(GameObject ship)
    {
        Container[] chests = ChestsOf(ship);
        int items = chests.Sum(c => c.GetInventory() != null ? c.GetInventory().NrOfItems() : 0);
        string result = $"{chests.Length} chests, {items} items";
        ModLog.Verbose($"ControllerTestHooks.ChestsNear: {result}");
        return result;
    }

    /// Puts three items into the chest of stool 0 the way a player's move would save them: "filled".
    [TestHook("BoatStoolChests.ctrl.fillFirst")]
    private static string FillFirst(GameObject ship)
    {
        string id = BoatId(ship);
        Container chest = ChestsOf(ship).FirstOrDefault(c => KeyOf(c) == ChestKey.Format(id, 0));
        if (chest == null)
        {
            return "FAIL: no chest for stool 0";
        }

        ZNetView view = chest.GetComponent<ZNetView>();
        view.ClaimOwnership();
        Inventory inventory = new("ctrl-fill", null, 5, 2);
        inventory.AddItem("Wood", 20, 1, 0, 0L, string.Empty, new Vector2i(0, 0), false);
        inventory.AddItem("Resin", 5, 1, 0, 0L, string.Empty, new Vector2i(2, 0), false);
        inventory.AddItem("Stone", 7, 1, 0, 0L, string.Empty, new Vector2i(4, 1), false);
        ZPackage package = new();
        inventory.Save(package);
        view.GetZDO().Set(ZDOVars.s_items, package.GetArray());
        ModLog.Verbose($"ControllerTestHooks.FillFirst: chest {KeyOf(chest)} filled with 3 items");
        return "filled";
    }

    /// What the journal file says about stool 0 of the ship: "journal has stool 0 with 3 cells".
    [TestHook("BoatStoolChests.ctrl.journal")]
    private static string Journal(GameObject ship)
    {
        string key = ChestKey.Format(BoatId(ship), 0);
        JournalChest chest = JournalFile.Load().FirstOrDefault(c => c.Key == key);
        string result = chest == null
            ? "journal has no stool 0"
            : $"journal has stool 0 with {chest.Cells.Count} cells";
        ModLog.Verbose($"ControllerTestHooks.Journal: {result}");
        return result;
    }

    /// Fills stool 0's chest with scattered partial stacks and re-packs it: "stacks 5 -> 2, wood 90".
    [TestHook("BoatStoolChests.ctrl.repack")]
    private static string Repack(GameObject ship)
    {
        string key = ChestKey.Format(BoatId(ship), 0);
        Container chest = ChestsOf(ship).FirstOrDefault(c => KeyOf(c) == key);
        StoolChestController controller = StoolChestController.Instance;
        if (chest == null || controller == null)
        {
            return "FAIL: no chest for stool 0";
        }

        ZNetView view = chest.GetComponent<ZNetView>();
        view.ClaimOwnership();
        Inventory scattered = new("ctrl-repack", null, 5, 2);
        scattered.AddItem("Wood", 20, 1, 0, 0L, string.Empty, new Vector2i(1, 0), false);
        scattered.AddItem("Wood", 30, 1, 0, 0L, string.Empty, new Vector2i(3, 1), false);
        scattered.AddItem("Wood", 40, 1, 0, 0L, string.Empty, new Vector2i(4, 1), false);
        scattered.AddItem("Resin", 5, 1, 0, 0L, string.Empty, new Vector2i(0, 1), false);
        ZPackage package = new();
        scattered.Save(package);
        view.GetZDO().Set(ZDOVars.s_items, package.GetArray());
        bool changed = controller.RepackNow(key);
        Inventory after = new("ctrl-after", null, 5, 2);
        after.Load(new ZPackage(view.GetZDO().GetByteArray(ZDOVars.s_items)));
        int wood = after.GetAllItems().Where(i => i.m_dropPrefab != null && i.m_dropPrefab.name == "Wood")
            .Sum(i => i.m_stack);
        string result = $"repacked {changed}, stacks 4 -> {after.NrOfItems()}, wood {wood}";
        ModLog.Verbose($"ControllerTestHooks.Repack: {result}");
        return result;
    }

    /// Writes the journal snapshot now, as the 60 s timer would: "snapshot ok".
    [TestHook("BoatStoolChests.ctrl.snapshot")]
    private static string Snapshot()
    {
        bool saved = StoolChestController.Instance != null && StoolChestController.Instance.Snapshot();
        ModLog.Verbose($"ControllerTestHooks.Snapshot: returns {saved}");
        return saved ? "snapshot ok" : "FAIL: no controller or save failed";
    }

    /// How the boat's own chest is stored: "containers 1, own ZNetView False, same ZDO as ship True, rootOverride
    /// True".
    [TestHook("BoatStoolChests.ctrl.probeBoatChest")]
    private static string ProbeBoatChest(GameObject ship)
    {
        ZNetView shipView = ship != null ? ship.GetComponent<ZNetView>() : null;
        Container[] containers = ship != null ? ship.GetComponentsInChildren<Container>(true) : new Container[0];
        string detail = string.Join("; ", containers.Select(c =>
        {
            ZNetView own = c.GetComponent<ZNetView>();
            ZNetView root = c.m_rootObjectOverride != null ? c.m_rootObjectOverride.GetComponent<ZNetView>() : null;
            ZNetView used = root != null ? root : own;
            return
                $"{c.name} {c.m_width}x{c.m_height} ownView {own != null} " +
                $"rootOverride {c.m_rootObjectOverride != null} " +
                $"sameZdoAsShip {used != null && shipView != null && used.GetZDO() == shipView.GetZDO()}";
        }));
        string result = $"containers {containers.Length}: {detail}";
        ModLog.Verbose($"ControllerTestHooks.ProbeBoatChest: {result}");
        return result;
    }

    /// Breaks the ship the way the game does when its last piece is gone: "destroyed".
    [TestHook("BoatStoolChests.ctrl.destroyShip")]
    private static string DestroyShip(GameObject ship)
    {
        ZNetView view = ship != null ? ship.GetComponent<ZNetView>() : null;
        bool found = view != null;
        if (found)
        {
            view.ClaimOwnership();
            ZNetScene.instance.Destroy(ship);
        }

        ModLog.Verbose($"ControllerTestHooks.DestroyShip: returns {found}");
        return found ? "destroyed" : "FAIL: no ship";
    }

    /// Every stool chest and every cargo crate this mod made, in the whole world: "2 chests, 1 crates, 3 crate items".
    [TestHook("BoatStoolChests.ctrl.world")]
    private static string World()
    {
        int chests = 0;
        int crates = 0;
        int items = 0;
        foreach (Container container in Object.FindObjectsByType<Container>(FindObjectsSortMode.None))
        {
            ZNetView view = container.GetComponent<ZNetView>();
            ZDO zdo = view != null ? view.GetZDO() : null;
            if (zdo != null && zdo.GetString(StoolChestController.KeyHash).Length > 0)
            {
                chests++;
            }
            else if (zdo != null && zdo.GetInt(CrateDropper.CrateMarkHash) == 1)
            {
                crates++;
                items += container.GetInventory() != null ? container.GetInventory().NrOfItems() : 0;
            }
        }

        string result = $"{chests} chests, {crates} crates, {items} crate items";
        ModLog.Verbose($"ControllerTestHooks.World: {result}");
        return result;
    }

    /// Destroys every crate this mod made: "removed N".
    [TestHook("BoatStoolChests.ctrl.removeCrates")]
    private static string RemoveCrates()
    {
        int removed = 0;
        foreach (Container container in Object.FindObjectsByType<Container>(FindObjectsSortMode.None))
        {
            ZNetView view = container.GetComponent<ZNetView>();
            if (view != null && view.GetZDO() != null && view.GetZDO().GetInt(CrateDropper.CrateMarkHash) == 1)
            {
                view.ClaimOwnership();
                ZNetScene.instance.Destroy(container.gameObject);
                removed++;
            }
        }

        ModLog.Verbose($"ControllerTestHooks.RemoveCrates: returns {removed}");
        return $"removed {removed}";
    }

    /// Removes the ship's chests and forgets the ship: "removed 3".
    [TestHook("BoatStoolChests.ctrl.removeChests")]
    private static string RemoveChests(GameObject ship)
    {
        StoolChestController controller = StoolChestController.Instance;
        ZNetView view = ship != null ? ship.GetComponent<ZNetView>() : null;
        if (controller == null || view == null)
        {
            return "FAIL: no controller or no ship";
        }

        return $"removed {controller.Remove(BoatId(ship), view.GetZDO().m_uid)}";
    }

    private static string BoatId(GameObject ship)
    {
        ZNetView view = ship != null ? ship.GetComponent<ZNetView>() : null;
        return view != null && view.GetZDO() != null
            ? view.GetZDO().GetString(BoatIdentity.BoatIdHash, string.Empty)
            : "";
    }

    private static string KeyOf(Container chest)
    {
        ZNetView view = chest.GetComponent<ZNetView>();
        return view != null && view.GetZDO() != null ? view.GetZDO().GetString(StoolChestController.KeyHash) : "";
    }

    private static Container[] ChestsOf(GameObject ship)
    {
        string id = BoatId(ship);
        return ship == null || id.Length == 0
            ? new Container[0]
            : Object.FindObjectsByType<Container>(FindObjectsSortMode.None).Where(c =>
                    KeyOf(c).StartsWith(id) && Vector3.Distance(c.transform.position, ship.transform.position) < Reach)
                .ToArray();
    }
}
