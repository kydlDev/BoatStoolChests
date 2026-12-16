// VaultTestHooks.cs - DrakesTestLab hooks for T-024: journal snapshot of the boat slots and their rows.

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Hooks for the server's safety net of the slot storage (D-022, T-024): write the journal now and read the rows of
///     one boat back from the file, and remember the boat id so its rows can be checked after the ship is gone.
/// </summary>
internal static class VaultTestHooks
{
    private static string _boatId = string.Empty;

    /// Writes the ship's slots into the journal now: "snapshot ok".
    [TestHook("BoatStoolChests.vault.snapshot")]
    private static string Snapshot(GameObject ship)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        bool saved = zdo != null && BoatVault.Snapshot(new List<ZDO> { zdo }) == 1;
        _boatId = zdo != null ? zdo.GetString(BoatIdentity.BoatIdHash, string.Empty) : string.Empty;
        string result = saved ? "snapshot ok" : "FAIL: no ship or not saved";
        ModLog.Verbose($"VaultTestHooks.Snapshot: boat {_boatId}, returns {result}");
        return result;
    }

    /// The journal rows of the remembered boat: "rows 4: slot0 Stone 3 | slot1 Wood 7" or "rows 0".
    [TestHook("BoatStoolChests.vault.journal")]
    private static string Journal()
    {
        var rows = JournalFile.Load()
            .Where(c => ChestKey.TryParse(c.Key, out string id, out _) && id == _boatId).ToList();
        IEnumerable<string> filled = rows.Where(r => r.Cells.Count > 0).OrderBy(r => r.Key).Select(r =>
        {
            ChestKey.TryParse(r.Key, out _, out int slot);
            return $"slot{slot} " + string.Join(" ", r.Cells.GroupBy(c => c.Prefab).OrderBy(g => g.Key)
                .Select(g => $"{g.Key} {g.Sum(c => c.Stack)}"));
        });
        string result = $"rows {rows.Count}" + (rows.Count > 0 ? ": " + string.Join(" | ", filled) : string.Empty);
        ModLog.Verbose($"VaultTestHooks.Journal: boat {_boatId}, returns {result}");
        return result;
    }

    /// Empties one slot of the ship (0 boat chest, k + 1 stool k) as if its items were lost: "emptied slot 1".
    [TestHook("BoatStoolChests.vault.emptySlot")]
    private static string EmptySlot(GameObject ship, int slot)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        ShipLayout layout = zdo != null ? VanillaChestViews.LayoutOf(zdo) : null;
        string result = "FAIL: no ship";
        if (layout != null)
        {
            List<List<ItemDrop.ItemData>> slots = BoatSlots.ReadAll(zdo, layout.Sizes);
            slots[slot] = new List<ItemDrop.ItemData>();
            BoatSlots.WriteAll(zdo, layout.Sizes, slots);
            result = $"emptied slot {slot}";
        }

        ModLog.Verbose($"VaultTestHooks.EmptySlot: returns {result}");
        return result;
    }

    /// Sends the F6 restore button's message for this ship (the same KyRpc message the button sends): "sent True".
    [TestHook("BoatStoolChests.admin.restore")]
    private static string Restore(GameObject ship)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        var package = new ZPackage();
        package.Write(zdo != null ? zdo.m_uid : ZDOID.None);
        bool sent = KyRpc.ToServer(BoatAdmin.RestoreRpc, package);
        ModLog.Verbose($"VaultTestHooks.Restore: returns sent {sent}");
        return $"sent {sent}";
    }

    /// The last answer the server sent to the F6 page: "Restored 1 empty chests (7 items)".
    [TestHook("BoatStoolChests.admin.last")]
    private static string Last()
    {
        string result = BoatAdmin.LastResult;
        ModLog.Verbose($"VaultTestHooks.Last: returns {result}");
        return result;
    }

    /// Asks the server (the page's KyRpc check) and returns the last known answer: "restorable 1".
    [TestHook("BoatStoolChests.admin.check")]
    private static string Check(GameObject ship)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        var package = new ZPackage();
        package.Write(zdo != null ? zdo.m_uid : ZDOID.None);
        KyRpc.ToServer(BoatAdmin.CheckRpc, package);
        string result = $"restorable {BoatAdmin.Restorable}";
        ModLog.Verbose($"VaultTestHooks.Check: returns {result}");
        return result;
    }

    /// Every crate this mod made: where it is and how its physics run: "crates 1: y 54.51 ground 53.00 kinematic False
    /// sleeping False owner True".
    [TestHook("BoatStoolChests.vault.crates")]
    private static string Crates()
    {
        var parts = new List<string>();
        foreach (Container c in Object.FindObjectsByType<Container>(FindObjectsSortMode.None))
        {
            ZNetView view = c.GetComponent<ZNetView>();
            ZDO zdo = view != null ? view.GetZDO() : null;
            if (zdo != null && zdo.GetInt(CrateDropper.CrateMarkHash) == 1)
            {
                Rigidbody body = c.GetComponent<Rigidbody>();
                Vector3 at = c.transform.position;
                float ground = ZoneSystem.instance.GetGroundHeight(at);
                parts.Add($"y {at.y:F2} ground {ground:F2} kinematic {body != null && body.isKinematic} " +
                          $"sleeping {body != null && body.IsSleeping()} owner {view.IsOwner()}");
            }
        }

        string result = $"crates {parts.Count}: " + string.Join(" | ", parts);
        ModLog.Verbose($"VaultTestHooks.Crates: returns {result}");
        return result;
    }

    /// "landed" when every crate of this mod is within 0.2 m of the ground (or floating on water), else the height.
    [TestHook("BoatStoolChests.vault.landed")]
    private static string Landed()
    {
        float worst = 0f;
        foreach (Container c in Object.FindObjectsByType<Container>(FindObjectsSortMode.None))
        {
            ZDO zdo = c.GetComponent<ZNetView>()?.GetZDO();
            if (zdo != null && zdo.GetInt(CrateDropper.CrateMarkHash) == 1)
            {
                Vector3 at = c.transform.position;
                float rest = Mathf.Max(ZoneSystem.instance.GetGroundHeight(at), Floating.GetLiquidLevel(at));
                worst = Mathf.Max(worst, at.y - rest);
            }
        }

        string result = worst < 0.2f ? "landed" : $"FAIL: a crate hangs {worst:F2} m above the ground";
        ModLog.Verbose($"VaultTestHooks.Landed: returns {result}");
        return result;
    }
}
