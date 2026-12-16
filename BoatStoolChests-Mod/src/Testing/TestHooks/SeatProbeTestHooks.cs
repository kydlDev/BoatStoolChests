// SeatProbeTestHooks.cs - DrakesTestLab hooks for idea S1: can the server see which stool a player sits on?

using System.Linq;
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
        string result;
        Chair[] chairs = ship != null ? ship.GetComponentsInChildren<Chair>(true) : new Chair[0];
        Player player = Player.m_localPlayer;
        if (player == null || index < 0 || index >= chairs.Length)
        {
            result = $"FAIL: {chairs.Length} chairs, player {player != null}";
        }
        else
        {
            if (player.IsAttached())
            {
                player.AttachStop();
            }

            player.transform.position = chairs[index].transform.position + Vector3.up * 0.3f;
            bool sat = chairs[index].Interact(player, false, false);
            result = $"sitting on stool {index} ({chairs[index].name}), interact {sat}, attached {player.IsAttached()}";
        }

        ModLog.Verbose($"SeatProbeTestHooks.Sit: returns {result}");
        return result;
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
