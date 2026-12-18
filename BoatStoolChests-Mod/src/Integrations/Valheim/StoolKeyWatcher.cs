// StoolKeyWatcher.cs - opens the chest of the seat the player looks at when the stool chest key is pressed.

// kydl:read-only-observer - only reads what the local player looks at; it never drives a creature.

using System;
using BoatStoolChests.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>Watches the key every frame; KyKey ignores it while chat, console or a menu has the input.</summary>
internal sealed class StoolKeyWatcher : MonoBehaviour
{
    private static readonly Func<Chair, Humanoid, bool> InReach =
        AccessTools.MethodDelegate<Func<Chair, Humanoid, bool>>(AccessTools.Method(typeof(Chair), "InUseDistance"));

    private void Update()
    {
        Player player = Player.m_localPlayer;
        bool pressed = player != null && StoolKey.Pressed();
        ModLog.Every("StoolKeyWatcher.Update", RuleLog.StatusSeconds,
            $"StoolKeyWatcher.Update: watching for the stool chest key, player {player != null}");
        if (!pressed)
        {
            ModLog.Every("StoolKeyWatcher.Update.idle", RuleLog.StatusSeconds,
                $"StoolKeyWatcher.Update: returns, pressed {pressed}");
            return;
        }

        GameObject hovered = player.GetHoverObject();
        Chair chair = hovered != null ? hovered.GetComponentInParent<Chair>() : null;
        bool near = IsInReach(chair, player);
        bool used = near && StoolWindowClient.TryStart(chair, false);
        ModLog.Info($"Stool chest key: looking at {(hovered != null ? hovered.name : "nothing")}, seat " +
                    $"{chair != null}, in reach {near}, opened {used}");
    }

    /// The same reach the game asks for Use: far away the hover shows no key and the key does nothing.
    internal static bool IsInReach(Chair chair, Humanoid human)
    {
        bool near = chair != null && human != null && InReach(chair, human);
        ModLog.Every("StoolKeyWatcher.IsInReach", 5f, $"StoolKeyWatcher.IsInReach: returns {near}");
        return near;
    }
}
