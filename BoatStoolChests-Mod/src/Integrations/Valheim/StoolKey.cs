// StoolKey.cs - the player's own key for the stool chests: is it held, was it pressed on a seat, and how it reads.

using System.Linq;
using BepInEx.Configuration;
using BoatStoolChests.Configuration;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     Reads [Controls] Open Stool Chest Key through ZInput. The game's own "alternative" key is not used for the
///     keyboard: it may be bound to anything, so the hover text could name a key that does nothing.
/// </summary>
internal static class StoolKey
{
    private static KeyboardShortcut Bound => ModSettings.StoolChestKey.Value;

    /// Every key of the combination is down right now.
    internal static bool Held()
    {
        KeyboardShortcut key = Bound;
        bool held = key.MainKey != KeyCode.None && ZInput.GetKey(key.MainKey) && key.Modifiers.All(Down);
        ModLog.Every("StoolKey.Held", 5f, $"StoolKey.Held: returns {held}");
        return held;
    }

    /// The key went down this frame while the keys held with it were down.
    internal static bool Pressed()
    {
        KeyboardShortcut key = Bound;
        bool pressed = key.MainKey != KeyCode.None && ZInput.GetKeyDown(key.MainKey) && key.Modifiers.All(Down);
        ModLog.Every("StoolKey.Pressed", 5f, $"StoolKey.Pressed: returns {pressed}");
        return pressed;
    }

    /// The key as the hover text shows it; a controller keeps the game's alternative interact.
    internal static string Label()
    {
        string label = ZInput.IsGamepadActive()
            ? Localization.instance.Localize("$KEY_AltPlace + $KEY_Use")
            : KeyLabel.Of(Bound.MainKey.ToString(), Bound.Modifiers.Select(m => m.ToString()));
        ModLog.Every("StoolKey.Label", 5f, $"StoolKey.Label: returns {label}");
        return label;
    }

    private static bool Down(KeyCode code)
    {
        bool down = ZInput.GetKey(code);
        ModLog.Every("StoolKey.Down", 5f, $"StoolKey.Down({code}): returns {down}");
        return down;
    }
}
