// SeaTestHooks.cs - DrakesTestLab hooks for the sea trial: a real Karve on real water, pushed away and brought to rest.

using System;
using System.Collections.Generic;
using System.Globalization;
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
            bool moving = body.linearVelocity.magnitude > 0.5f;
            boat.Forward();
            result = moving ? "sailing" : "starting";
        }

        ModLog.Verbose($"SeaTestHooks.Sail: returns {result}");
        return result;
    }

    /// Puts the ship 6 m in front of the player, upright, at rest, half a metre above the water: "lowered".
    [TestHook("BoatStoolChests.sea.lower")]
    private static string Lower(GameObject ship)
    {
        Player player = Player.m_localPlayer;
        Rigidbody body = ship != null ? ship.GetComponent<Rigidbody>() : null;
        string result = "FAIL: no ship or player";
        if (player != null && body != null && ZoneSystem.instance != null)
        {
            Vector3 at = player.transform.position + player.transform.forward * 6f;
            at.y = ZoneSystem.instance.m_waterLevel + 0.5f;
            var upright = Quaternion.Euler(0f, ship.transform.eulerAngles.y, 0f);
            ship.transform.SetPositionAndRotation(at, upright);
            body.position = at;
            body.rotation = upright;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            result = "lowered";
        }

        ModLog.Verbose($"SeaTestHooks.Lower: returns {result}");
        return result;
    }

    /// Is the area where the ship goes loaded? "zone ready" or "zone loading".
    [TestHook("BoatStoolChests.sea.zoneReady")]
    private static string ZoneReady()
    {
        Player player = Player.m_localPlayer;
        bool ready = player != null && ZoneSystem.instance != null && !player.IsTeleporting() &&
                     ZoneSystem.instance.IsZoneLoaded(player.transform.position) &&
                     ZoneSystem.instance.IsZoneLoaded(player.transform.position + player.transform.forward * 20f);
        string result = ready ? "zone ready" : "zone loading";
        ModLog.Verbose($"SeaTestHooks.ZoneReady: returns {result}");
        return result;
    }

    /// Is the hull floating upright and settled on water? "afloat ...", "capsized ...", "airborne ..." or "aground
    /// ...".
    [TestHook("BoatStoolChests.sea.afloat")]
    private static string Afloat(GameObject ship)
    {
        string result = "FAIL: no ship or zone system";
        Rigidbody body = ship != null ? ship.GetComponent<Rigidbody>() : null;
        if (body != null && ZoneSystem.instance != null)
        {
            float water = ZoneSystem.instance.m_waterLevel;
            float y = ship.transform.position.y;
            float ground = ZoneSystem.instance.GetGroundHeight(ship.transform.position);
            float up = Vector3.Dot(ship.transform.up, Vector3.up);
            string state = "afloat";
            if (up < 0.9f)
            {
                state = "capsized";
            }
            else if (ground >= water - 2f)
            {
                state = "aground";
            }
            else if (Mathf.Abs(y - water) > 1.5f || Mathf.Abs(body.linearVelocity.y) > 0.5f)
            {
                state = "airborne";
            }

            result = FormattableString.Invariant($"{state} y {y:0.0} water {water:0.0} up {up:0.00}");
        }

        ModLog.Verbose($"SeaTestHooks.Afloat: returns {result}");
        return result;
    }

    /// World height (the generator's, as the game sees it) on a 3000 m grid, to compare with a map export: "x,z=h ...".
    [TestHook("BoatStoolChests.sea.heights")]
    private static string Heights()
    {
        var parts = new List<string>();
        for (int x = -9000; x <= 9000; x += 3000)
        {
            for (int z = -9000; z <= 9000; z += 3000)
            {
                float h = WorldGenerator.instance.GetHeight(x, z);
                int biome = (int)WorldGenerator.instance.GetBiome(x, z);
                parts.Add(FormattableString.Invariant($"{x},{z}={h:0.0}/{biome}"));
            }
        }

        string result = "water " + FormattableString.Invariant($"{ZoneSystem.instance.m_waterLevel:0.0}") + " | " +
                        string.Join(" ", parts);
        ModLog.Verbose($"SeaTestHooks.Heights: returns {result}");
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
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        ModLog.Verbose($"SeaTestHooks.Brake: returns {body != null}");
        return body != null ? "braked" : "FAIL: no ship body";
    }

    /// The world generator (it answers for zones that are not loaded, unlike the ground height, which reads 0 there):
    /// Ocean biome and well below the surface at the spot and 100 m around it.
    private static bool IsOpenOcean(float x, float z, float water)
    {
        WorldGenerator generator = WorldGenerator.instance;
        bool open = generator != null;
        float[] offsets = { 0f, 100f, -100f };
        for (int i = 0; open && i < 5; i++)
        {
            float px = x + (i == 1 || i == 2 ? offsets[i] : 0f);
            float pz = z + (i == 3 || i == 4 ? offsets[i - 2] : 0f);
            open = generator.GetBiome(px, pz) == Heightmap.Biome.Ocean && generator.GetHeight(px, pz) < water - 14f;
        }

        return open;
    }

    private static void FindSpots(Vector3 origin, float water)
    {
        for (float radius = 150f; radius <= 3000f && Spots.Count < MaxSpots; radius += 150f)
        {
            for (int step = 0; step < 16 && Spots.Count < MaxSpots; step++)
            {
                float angle = step * Mathf.PI / 8f;
                var at = new Vector3(origin.x + Mathf.Cos(angle) * radius, 0f, origin.z + Mathf.Sin(angle) * radius);
                if (IsOpenOcean(at.x, at.z, water))
                {
                    at.y = water + 2f;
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
}
