// KeyTestHooks.cs - DrakesTestLab hooks for the key press tests: aim the player at a seat, read sat / open.

using System;
using System.Linq;
using BoatStoolChests.Integrations.Harmony;
using BoatStoolChests.Integrations.Valheim;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>Sets up what a player sees; the key itself is the lab's pressKey step.</summary>
internal static class KeyTestHooks
{
    private static readonly AccessTools.FieldRef<GameCamera, float> CameraDistance =
        AccessTools.FieldRefAccess<GameCamera, float>("m_distance");

    private static readonly AccessTools.FieldRef<Player, Quaternion> LookYaw =
        AccessTools.FieldRefAccess<Player, Quaternion>("m_lookYaw");

    private static readonly AccessTools.FieldRef<Player, float> LookPitch =
        AccessTools.FieldRefAccess<Player, float>("m_lookPitch");

    /// Stands the player inboard of the seat in first person, looking at it: "hover seat True (name)".
    [TestHook("BoatStoolChests.keys.aim")]
    private static string Aim(GameObject ship, string kind, int index)
    {
        Chair chair = WindowTestHooks.Find(ship, kind, index);
        Player player = Player.m_localPlayer;
        string result = "FAIL: no chair, player or camera";
        if (chair != null && player != null && GameCamera.instance != null)
        {
            Transform seat = chair.m_attachPoint != null ? chair.m_attachPoint : chair.transform;
            Vector3 inboard = Vector3.ProjectOnPlane(ship.transform.position - seat.position, Vector3.up).normalized;
            player.transform.position = seat.position + inboard * 0.9f + Vector3.up * 0.1f;
            CameraDistance(GameCamera.instance) = 0f;
            Collider shape = chair.GetComponentInChildren<Collider>();
            Vector3 aim = shape != null ? shape.bounds.center : chair.transform.position;
            Vector3 look = Quaternion.LookRotation(aim - player.m_eye.position).eulerAngles;
            // the game rebuilds the look direction from these two every frame
            LookYaw(player) = Quaternion.Euler(0f, look.y, 0f);
            LookPitch(player) = Mathf.DeltaAngle(0f, look.x);
            ForcedHoverPatch.Forced = chair.gameObject;
            GameObject hovered = player.GetHoverObject();
            Chair seen = hovered != null ? hovered.GetComponentInParent<Chair>() : null;
            result = $"hover seat {seen == chair} ({(hovered != null ? hovered.name : "nothing")})";
            LogRay(chair, player);
        }

        ModLog.Verbose($"KeyTestHooks.Aim: kind {kind}, index {index}, returns {result}");
        return result;
    }

    /// Logs the colliders on the ray the game's hover code casts (camera, forward, 50 m), nearest first.
    private static bool LogRay(Chair chair, Player player)
    {
        Transform cam = GameCamera.instance.transform;
        int mask = LayerMask.GetMask("item", "piece", "piece_nonsolid", "Default", "static_solid", "Default_small",
            "character", "character_net", "terrain", "vehicle", "character_ghost");
        RaycastHit[] hits = Physics.RaycastAll(cam.position, cam.forward, 50f, mask);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        string list = string.Join("; ", hits.Take(6).Select(Describe));
        string layer = LayerMask.LayerToName(chair.gameObject.layer);
        ModLog.Info(
            $"KeyTestHooks.LogRay: camera {cam.position}, forward {cam.forward}, eye {player.m_eye.position}, " +
            $"seat {chair.name} at {chair.transform.position} layer {layer}, {hits.Length} hits: {list}");
        return hits.Length > 0;
    }

    private static string Describe(RaycastHit hit)
    {
        Collider shape = hit.collider;
        string body = shape.attachedRigidbody != null ? shape.attachedRigidbody.name : "<none>";
        return $"{shape.transform.parent?.name}/{shape.name} {LayerMask.LayerToName(shape.gameObject.layer)} " +
               $"{hit.distance:F2}m trigger {shape.isTrigger} body {body}";
    }

    /// "attached False, open True".
    [TestHook("BoatStoolChests.keys.state")]
    private static string State()
    {
        Player player = Player.m_localPlayer;
        string result = $"attached {player != null && player.IsAttached()}, open {StoolWindowClient.IsOpen}";
        ModLog.Verbose($"KeyTestHooks.State: returns {result}");
        return result;
    }
}
