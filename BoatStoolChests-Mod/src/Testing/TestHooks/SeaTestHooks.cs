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
    private const int MaxSpots = 8;
    private static readonly List<Vector3> Spots = new();
    private static Vector3 _mark;
    private static int _spot = -1;
    private static float _hopUntil;

    /// Forgets the water spots found so far: "reset".
    [TestHook("BoatStoolChests.sea.reset")]
    private static string Reset()
    {
        Spots.Clear();
        _spot = -1;
        _hopUntil = 0f;
        ModLog.Verbose("SeaTestHooks.Reset: spots cleared, returns reset");
        return "reset";
    }

    /// Brings the player to deep water. Call it again until it says "at sea": it teleports to the next spot while the
    /// ground under the player is not deep water (what the world generator promised can differ from the loaded ground).
    [TestHook("BoatStoolChests.sea.seek")]
    private static string Seek()
    {
        Player player = Player.m_localPlayer;
        string result = "FAIL: no player or no zone system";
        if (player != null && ZoneSystem.instance != null)
        {
            float water = ZoneSystem.instance.m_waterLevel;
            if (Spots.Count == 0 && _spot < 0)
            {
                FindSpots(player.transform.position, water);
            }

            bool deep = ZoneSystem.instance.GetGroundHeight(player.transform.position) < water - Deep;
            if (player.IsTeleporting() || Time.time < _hopUntil)
            {
                result = "moving";
            }
            else if (deep && _spot >= 0)
            {
                result = "at sea";
            }
            else if (_spot + 1 < Spots.Count)
            {
                _spot++;
                player.TeleportTo(Spots[_spot], Quaternion.identity, true);
                _hopUntil = Time.time + 6f;
                result = $"moving to spot {_spot} of {Spots.Count}";
            }
            else
            {
                result = $"FAIL: no deep water (tried {Spots.Count} spots)";
            }
        }

        ModLog.Verbose($"SeaTestHooks.Seek: {result}");
        return result;
    }

    /// Puts the player on the ship's deck: "aboard".
    [TestHook("BoatStoolChests.sea.board")]
    private static string Board(GameObject ship)
    {
        Player player = Player.m_localPlayer;
        Ship boat = ship != null ? ship.GetComponent<Ship>() : null;
        string result = "FAIL: no ship or player";
        if (player != null && boat != null)
        {
            result = boat.IsPlayerInBoat(player) ? "aboard" : "boarding";
            if (result == "boarding" && !player.IsTeleporting())
            {
                player.TeleportTo(ship.transform.position + Vector3.up * 1.5f, ship.transform.rotation, false);
            }
        }

        ModLog.Verbose($"SeaTestHooks.Board: {result}");
        return result;
    }

    /// Sails the way a player does at the helm. Call it until it says "sailing": it pushes the helm forward while the
    /// hull is slower than 0.5 m/s, and reports "sailing" once it is faster.
    [TestHook("BoatStoolChests.sea.sail")]
    private static string Sail(GameObject ship)
    {
        Ship boat = ship != null ? ship.GetComponent<Ship>() : null;
        Rigidbody body = ship != null ? ship.GetComponent<Rigidbody>() : null;
        string result = "FAIL: no ship";
        if (boat != null && body != null)
        {
            bool moving = body.velocity.magnitude > 0.5f;
            if (!moving)
            {
                boat.Forward();
            }

            result = moving ? "sailing" : "starting";
        }

        ModLog.Verbose($"SeaTestHooks.Sail: returns {result}");
        return result;
    }

    /// Stops the boat at the helm: "stopped".
    [TestHook("BoatStoolChests.sea.stop")]
    private static string Stop(GameObject ship)
    {
        Ship boat = ship != null ? ship.GetComponent<Ship>() : null;
        if (boat != null)
        {
            boat.Backward();
            boat.Backward();
        }

        ModLog.Verbose($"SeaTestHooks.Stop: returns {boat != null}");
        return boat != null ? "stopped" : "FAIL: no ship";
    }

    /// Stops the hull dead, as a beach or a dock would: "braked". A coasting Karve needs minutes to rest on its own.
    [TestHook("BoatStoolChests.sea.brake")]
    private static string Brake(GameObject ship)
    {
        Rigidbody body = ship != null ? ship.GetComponent<Rigidbody>() : null;
        if (body != null)
        {
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        ModLog.Verbose($"SeaTestHooks.Brake: returns {body != null}");
        return body != null ? "braked" : "FAIL: no ship body";
    }

    private static void FindSpots(Vector3 origin, float water)
    {
        for (float radius = 150f; radius <= 3000f && Spots.Count < MaxSpots; radius += 150f)
        {
            for (int step = 0; step < 16 && Spots.Count < MaxSpots; step++)
            {
                float angle = step * Mathf.PI / 8f;
                var at = new Vector3(origin.x + Mathf.Cos(angle) * radius, 0f, origin.z + Mathf.Sin(angle) * radius);
                if (ZoneSystem.instance.GetGroundHeight(at) < water - Deep - 6f)
                {
                    at.y = water + 3f;
                    Spots.Add(at);
                }
            }
        }

        ModLog.Verbose($"SeaTestHooks.FindSpots: returns {Spots.Count} spots");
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
