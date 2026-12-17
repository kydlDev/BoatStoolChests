// KeyLabel.cs - pure rule: how a bound key combination is written for the player, e.g. Shift+E.

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>Writes a key and the keys held with it the way the game's hover texts do. Pure.</summary>
internal static class KeyLabel
{
    /// The held keys first, then the key itself; left and right Shift, Ctrl and Alt read the same. Empty without a key.
    internal static string Of(string main, IEnumerable<string> held)
    {
        string label = main == "None" ? string.Empty : string.Join("+", held.Append(main).Select(Short));
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"KeyLabel.Of(main={main}): returns {RuleLog.Shown(label)}");
        }

        return label;
    }

    private static string Short(string key)
    {
        string name = key.Replace("Left", string.Empty).Replace("Right", string.Empty);
        bool modifier = name == "Shift" || name == "Control" || name == "Alt";
        string shown = modifier ? name.Replace("Control", "Ctrl") : key;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"KeyLabel.Short(key={key}): returns {shown}");
        }

        return shown;
    }
}
