// SeatProbeTestHooks.cs - DrakesTestLab hooks for idea S1: can the server see which stool a player sits on?

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Finding hooks for idea S1 (server-only stool chests): the player sits on a stool and the report says what the
///     player's ZDO shows to the server (parent link to the ship, attach joint name).
/// </summary>
internal static class SeatProbeTestHooks
{
    /// Sits the local player on stool number index of the ship: "sitting on stool 0 (name)".
    [TestHook("BoatStoolChests.seat.sit")]
    private static string Sit(GameObject ship, int index)
    {
        Chair[] chairs = ship != null ? ship.GetComponentsInChildren<Chair>(true) : new Chair[0];
        string result = SitOn(index >= 0 && index < chairs.Length ? chairs[index] : null, index, chairs.Length);
        ModLog.Verbose($"SeatProbeTestHooks.Sit: returns {result}");
        return result;
    }

    /// Sits on stool number index in the stable stool order (kind "stool", the order of the chest keys) or at mast seat
    /// number index (kind "mast"): same answer as seat.sit.
    [TestHook("BoatStoolChests.seat.sitAt")]
    private static string SitAt(GameObject ship, string kind, int index)
    {
        Chair[] masts = ship != null
            ? ship.GetComponentsInChildren<Chair>(true).Where(c => c.m_name != BoatIdentity.StoolName).ToArray()
            : new Chair[0];
        List<Chair> stools = BoatIdentity.GetStools(ship);
        IReadOnlyList<Chair> pool = kind == "mast" ? masts : stools;
        string result = SitOn(index >= 0 && index < pool.Count ? pool[index] : null, index, pool.Count);
        ModLog.Verbose($"SeatProbeTestHooks.SitAt: kind {kind}, returns {result}");
        return result;
    }

    private static string SitOn(Chair chair, int index, int count)
    {
        Player player = Player.m_localPlayer;
        if (player == null || chair == null)
        {
            return $"FAIL: {count} chairs, player {player != null}";
        }

        if (player.IsAttached())
        {
            player.AttachStop();
        }

        Transform seat = chair.m_attachPoint != null ? chair.m_attachPoint : chair.transform;
        player.transform.position = seat.position + Vector3.up * 0.3f;
        bool sat = chair.Interact(player, false, false);
        return $"sitting on stool {index} ({chair.name}), interact {sat}, attached {player.IsAttached()}, " +
               $"distance {Vector3.Distance(player.transform.position, chair.transform.position):0.0} " +
               $"use {chair.m_useDistance:0.0}";
    }

    /// What the player's ZDO says: "parent ship True, joint attachpoint, chairs: a|b|c".
    [TestHook("BoatStoolChests.seat.zdo")]
    private static string Zdo(GameObject ship)
    {
        string result;
        Player player = Player.m_localPlayer;
        ZDO zdo = player != null ? player.GetComponent<ZNetView>()?.GetZDO() : null;
        ZDO shipZdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        if (zdo == null || shipZdo == null)
        {
            result = "FAIL: no player or ship ZDO";
        }
        else
        {
            bool parent = zdo.GetConnectionZDOID(ZDOExtraData.ConnectionType.SyncTransform) == shipZdo.m_uid;
            string joint = zdo.GetString(ZDOVars.s_attachJointHash);
            Vector3 rel = zdo.GetVec3(ZDOVars.s_relPosHash, Vector3.zero);
            string chairs = string.Join("|", ship.GetComponentsInChildren<Chair>(true)
                .Select(c => $"{c.name}:{(c.m_attachPoint != null ? c.m_attachPoint.name : "-")}"));
            result = $"parent ship {parent}, joint '{joint}', relPos {rel}, chairs: {chairs}";
        }

        ModLog.Verbose($"SeatProbeTestHooks.Zdo: returns {result}");
        return result;
    }

    /// The local player stands up from the seat: "standing, attached False".
    [TestHook("BoatStoolChests.seat.stand")]
    private static string Stand()
    {
        Player player = Player.m_localPlayer;
        if (player != null && player.IsAttached())
        {
            player.AttachStop();
        }

        string result = $"standing, attached {player != null && player.IsAttached()}";
        ModLog.Verbose($"SeatProbeTestHooks.Stand: returns {result}");
        return result;
    }
}
