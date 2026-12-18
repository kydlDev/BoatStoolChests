// ForcedHoverPatch.cs - lab only: makes the game's hover object a chosen seat while a key test runs.
// kydl:read-only-observer - it only names the object the local player looks at; it never drives a creature.

using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Harmony;

/// <summary>
///     The lab's player cannot look over the rail of a boat: the hull is always on the ray. The key tests check the key
///     (Shift+E opens, Use sits down, a new key works), not the ray, so the aim step names the seat as the hover
///     object. Without a test (nothing set, or the seat was destroyed) the game's own ray decides.
/// </summary>
[HarmonyPatch(typeof(Player), "FindHoverObject")]
internal static class ForcedHoverPatch
{
    /// The seat the key test looks at; null outside such a test.
    internal static GameObject Forced { get; set; }

    [HarmonyPostfix]
    private static void Postfix(Player __instance, ref GameObject hover)
    {
        bool forced = Forced != null && __instance == Player.m_localPlayer;
        if (forced)
        {
            hover = Forced;
            ModLog.Every("ForcedHoverPatch.Postfix", 5d, $"ForcedHoverPatch.Postfix: hover is {Forced.name}");
        }
    }
}
