// ControllerTestHooks.cs - DrakesTestLab hooks around a ship: break it, find and remove this mod's crates, probe it.

using System.Linq;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Ship hooks used by the vault and crate tests (D-012, D-022). The "ctrl." names stay from the first design so the
///     suite's tests keep their step names.
/// </summary>
internal static class ControllerTestHooks
{
    /// How the boat's own chest is stored: "containers 1: piece_chest 2x2 ownView False rootOverride True ...".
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
            return $"{c.name} {c.m_width}x{c.m_height} ownView {own != null} rootOverride " +
                   $"{c.m_rootObjectOverride != null} sameZdoAsShip " +
                   $"{used != null && shipView != null && used.GetZDO() == shipView.GetZDO()}";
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

        string result = found ? "destroyed" : "FAIL: no ship";
        ModLog.Verbose($"ControllerTestHooks.DestroyShip: returns {result}");
        return result;
    }

    /// Every cargo crate this mod made, in the loaded world: "1 crates, 3 crate items".
    [TestHook("BoatStoolChests.ctrl.world")]
    private static string World()
    {
        int crates = 0;
        int items = 0;
        foreach (Container container in Object.FindObjectsByType<Container>(FindObjectsSortMode.None))
        {
            ZDO zdo = container.GetComponent<ZNetView>()?.GetZDO();
            if (zdo != null && zdo.GetInt(CrateDropper.CrateMarkHash) == 1)
            {
                crates++;
                items += container.GetInventory() != null ? container.GetInventory().NrOfItems() : 0;
            }
        }

        string result = $"{crates} crates, {items} crate items";
        ModLog.Verbose($"ControllerTestHooks.World: returns {result}");
        return result;
    }

    /// Removes every cargo crate this mod made: "removed 1".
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
}
