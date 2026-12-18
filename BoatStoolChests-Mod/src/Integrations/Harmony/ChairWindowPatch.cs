// ChairWindowPatch.cs - Harmony patches on Chair: Shift+E on a stool or the mast of a boat opens the chest window.
// kydl:read-only-observer - the patch only compares the player who pressed Shift+E; it never drives a creature.

using System.Collections.Generic;
using BoatStoolChests.Integrations.Valheim;
using HarmonyLib;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Harmony;

/// <summary>
///     D-027. Shift+E (the game's alternative interact) on a seat of a boat with stool chests asks the server for the
///     chest window instead of sitting down; plain E still sits. Every other chair is left alone.
/// </summary>
[HarmonyPatch(typeof(Chair), nameof(Chair.Interact))]
internal static class ChairInteractPatch
{
    [HarmonyPrefix]
    private static bool Prefix(Chair __instance, Humanoid human, bool hold, bool alt, ref bool __result)
    {
        bool run = true;
        bool local = human != null && human == Player.m_localPlayer;
        // the keyboard key needs no check here: KyKey holds back the game's Use while it is held (StoolKeyWatcher opens
        // the chest), so the player does not sit down
        if (local && alt && ZInput.IsGamepadActive() && StoolWindowClient.TryStart(__instance, hold))
        {
            __result = true;
            run = false;
        }

        ModLog.Every("ChairInteractPatch.Prefix", 2d,
            $"ChairInteractPatch.Prefix: alt {alt}, hold {hold}, returns run={run}");
        return run;
    }
}

/// <summary>The hover text of such a seat names the Shift+E chest.</summary>
[HarmonyPatch(typeof(Chair), nameof(Chair.GetHoverText))]
internal static class ChairHoverPatch
{
    [HarmonyPostfix]
    private static void Postfix(Chair __instance, ref string __result)
    {
        // from afar the game shows "too far"; the key works only in reach, so the line shows only there
        if (StoolKeyWatcher.IsInReach(__instance, Player.m_localPlayer) &&
            StoolWindowClient.IsBoatSeat(__instance, out bool mast))
        {
            string what = mast ? "boat inventory" : "stool chest " + StoolNumber(__instance);
            __result += $"\n[<color=yellow><b>{StoolKey.Label()}</b></color>] {what}";
        }

        ModLog.Every("ChairHoverPatch.Postfix", 5d, $"ChairHoverPatch.Postfix: returns {__result.Length} characters");
    }

    // the stool order of a boat does not change: looked up once per stool, the hover text asks every frame
    private static readonly Dictionary<int, int> Numbers = new();

    /// The number of the stool on its boat (1, 2, 3 ...), the same number as its chest slot.
    private static int StoolNumber(Chair chair)
    {
        int id = chair.GetInstanceID();
        if (!Numbers.TryGetValue(id, out int number))
        {
            number = StoolWindowClient.SeatView(chair, out _, out int view) ? view : 0;
            Numbers[id] = number;
        }

        ModLog.Every("ChairHoverPatch.StoolNumber", 5d, $"ChairHoverPatch.StoolNumber: returns {number}");
        return number;
    }
}
