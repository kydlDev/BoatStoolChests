// SeaTestHooks.cs - DrakesTestLab hooks for the sea trial: a real Karve on real water, pushed away and brought to rest.

using System.Collections.Generic;
using System.Globalization;
using BoatStoolChests.Features.StoolChests.Domain;
using BoatStoolChests.Features.StoolChests.Infrastructure;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Hooks for the test that sails a boat: go to deep water, push the boat, measure where the chests are.
/// </summary>
internal static class SeaTestHooks
{
    private const float Deep = 8f;
    private static Vector3 _mark;

    /// Teleports the player to the nearest deep water within 3 km: "teleporting to x,z" or a FAIL text.
    [TestHook("BoatStoolChests.sea.go")]
    private static string Go()
    {
        Player player = Player.m_localPlayer;
        string result = "FAIL: no player or no zone system";
        if (player != null && ZoneSystem.instance != null)
        {
            float water = ZoneSystem.instance.m_waterLevel;
            Vector3 origin = player.transform.position;
            result = "FAIL: no deep water within 3000 m";
            for (float radius = 150f; radius <= 3000f && result.StartsWith("FAIL"); radius += 150f)
            {
                for (int step = 0; step < 16 && result.StartsWith("FAIL"); step++)
                {
                    float angle = step * Mathf.PI / 8f;
                    var at = new Vector3(origin.x + Mathf.Cos(angle) * radius, 0f,
                        origin.z + Mathf.Sin(angle) * radius);
                    if (ZoneSystem.instance.GetGroundHeight(at) < water - Deep)
                    {
                        at.y = water + 3f;
                        player.TeleportTo(at, Quaternion.identity, true);
                        result = $"teleporting to {at.x:0},{at.z:0}";
                    }
                }
            }
        }

        ModLog.Verbose($"SeaTestHooks.Go: {result}");
        return result;
    }

    /// "at sea" once the teleport is over and the water under the player is deep.
    [TestHook("BoatStoolChests.sea.arrived")]
    private static string Arrived()
    {
        Player player = Player.m_localPlayer;
        bool there = player != null && !player.IsTeleporting() && ZoneSystem.instance != null &&
                     ZoneSystem.instance.GetGroundHeight(player.transform.position) <
                     ZoneSystem.instance.m_waterLevel - Deep;
        string where = player != null && ZoneSystem.instance != null
            ? $"teleporting {player.IsTeleporting()}, at {player.transform.position}, ground " +
              $"{ZoneSystem.instance.GetGroundHeight(player.transform.position):0.0}, " +
              $"water {ZoneSystem.instance.m_waterLevel}"
            : "no player";
        ModLog.Verbose($"SeaTestHooks.Arrived: {where}, returns {there}");
        return there ? "at sea" : "not yet";
    }

    /// Remembers where the ship is now: "marked".
    [TestHook("BoatStoolChests.sea.mark")]
    private static string Mark(GameObject ship)
    {
        _mark = ship != null ? ship.transform.position : Vector3.zero;
        ModLog.Verbose($"SeaTestHooks.Mark: {_mark}");
        return "marked";
    }

    /// Gives the ship a shove along its bow, like a gust of wind: "pushed".
    [TestHook("BoatStoolChests.sea.push")]
    private static string Push(GameObject ship, float speed)
    {
        Rigidbody body = ship != null ? ship.GetComponent<Rigidbody>() : null;
        if (body != null)
        {
            body.AddForce(ship.transform.forward * speed, ForceMode.VelocityChange);
        }

        ModLog.Verbose($"SeaTestHooks.Push: speed {speed}, returns {body != null}");
        return body != null ? "pushed" : "FAIL: no ship body";
    }

    /// How far the ship is from the mark: "moved 23 m".
    [TestHook("BoatStoolChests.sea.moved")]
    private static string Moved(GameObject ship)
    {
        float metres = ship != null ? Vector3.Distance(ship.transform.position, _mark) : 0f;
        string result = $"moved {metres.ToString("0", CultureInfo.InvariantCulture)} m";
        ModLog.Verbose($"SeaTestHooks.Moved: {result}");
        return result;
    }

    /// Where the chests are compared with the stools of the ship: "3 chests within 1 m of their stools".
    [TestHook("BoatStoolChests.sea.chestsAtStools")]
    private static string ChestsAtStools(GameObject ship)
    {
        ZNetView view = ship != null ? ship.GetComponent<ZNetView>() : null;
        string id = view != null && view.GetZDO() != null
            ? view.GetZDO().GetString(BoatIdentity.BoatIdHash, string.Empty)
            : string.Empty;
        List<Chair> stools = ship != null ? BoatIdentity.GetStools(ship) : new List<Chair>();
        int near = 0;
        float worst = 0f;
        for (int i = 0; i < stools.Count && id.Length > 0; i++)
        {
            string key = ChestKey.Format(id, i);
            foreach (Container chest in Object.FindObjectsByType<Container>(FindObjectsSortMode.None))
            {
                ZNetView chestView = chest.GetComponent<ZNetView>();
                if (chestView != null && chestView.GetZDO() != null &&
                    chestView.GetZDO().GetString(StoolChestController.KeyHash) == key)
                {
                    float distance = Vector3.Distance(chest.transform.position, stools[i].transform.position);
                    worst = Mathf.Max(worst, distance);
                    near += distance < 1f ? 1 : 0;
                }
            }
        }

        string result =
            $"{near} chests within 1 m of their stools (worst {worst.ToString("0.0", CultureInfo.InvariantCulture)} m)";
        ModLog.Verbose($"SeaTestHooks.ChestsAtStools: {result}");
        return result;
    }
}
