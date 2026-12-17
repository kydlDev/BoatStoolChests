// HistoryTestHooks.cs - DrakesTestLab hooks for the journal snapshots (D-032): save, roll a chest back, reload.

using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>Acts out a world backup being loaded, without loading one.</summary>
internal static class HistoryTestHooks
{
    private static byte[] _kept;

    /// What the world save does: stamps the boats and writes the snapshot: "saved".
    [TestHook("BoatStoolChests.history.save")]
    private static string Save()
    {
        BoatHistory.OnWorldSave();
        ModLog.Verbose("HistoryTestHooks.Save: returns saved");
        return "saved";
    }

    /// Keeps the bytes of a hidden chest, as a world backup would: "kept".
    [TestHook("BoatStoolChests.history.keep")]
    private static string KeepChest(GameObject ship, int slot)
    {
        ZDO zdo = Zdo(ship);
        _kept = zdo?.GetByteArray(BoatSlots.SlotHash(slot));
        string result = _kept != null ? "kept" : "FAIL: no chest";
        ModLog.Verbose($"HistoryTestHooks.KeepChest: slot {slot}, returns {result}");
        return result;
    }

    /// Puts the kept bytes back without telling the journal, as loading the backup would: "rolled back".
    [TestHook("BoatStoolChests.history.rollback")]
    private static string Rollback(GameObject ship, int slot)
    {
        ZDO zdo = Zdo(ship);
        string result = "FAIL: nothing kept";
        if (zdo != null && _kept != null)
        {
            zdo.SetOwner(ZDOMan.GetSessionID());
            zdo.Set(BoatSlots.SlotHash(slot), _kept);
            result = "rolled back";
        }

        ModLog.Verbose($"HistoryTestHooks.Rollback: slot {slot}, returns {result}");
        return result;
    }

    /// What happens when a boat is first seen after a load.
    [TestHook("BoatStoolChests.history.reload")]
    private static string Reload(GameObject ship)
    {
        ZDO zdo = Zdo(ship);
        string result = zdo != null && BoatHistory.Restore(zdo) ? "reloaded" : "FAIL: nothing restored";
        ModLog.Verbose($"HistoryTestHooks.Reload: returns {result}");
        return result;
    }

    /// How many hidden chests of the boat count as having lost items.
    [TestHook("BoatStoolChests.history.glitched")]
    private static string Glitched(GameObject ship)
    {
        ZDO zdo = Zdo(ship);
        string result = zdo != null ? $"glitched {BoatLedger.Glitched(zdo).Count}" : "FAIL: no ship";
        ModLog.Verbose($"HistoryTestHooks.Glitched: returns {result}");
        return result;
    }

    private static ZDO Zdo(GameObject ship)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        ModLog.Verbose($"HistoryTestHooks.Zdo: returns {(zdo != null ? zdo.m_uid.ToString() : "none")}");
        return zdo;
    }
}
