// BoatSizeRule.cs - pure rule of the boat chest sizes an admin client reports to the server, and their file format.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     Decision D-041 (user, 2026-12-18): a dedicated server may not run the mod that enlarges the boat chest, so it
///     would size the stool chests from the vanilla chest. An admin's client reports the size of the boat chest it sees
///     and the server takes it only from an admin. This rule says which reported sizes are believable and keeps them
///     in a small text file, one line per boat prefab: hash,width,height. Pure: no Unity / Valheim types.
/// </summary>
internal static class BoatSizeRule
{
    /// No boat chest is wider or taller than this; a bigger report is refused.
    internal const int MaxSide = 64;

    /// True when a chest of this size is believable.
    internal static bool IsPlausible(int width, int height)
    {
        bool plausible = width >= 1 && width <= MaxSide && height >= 1 && height <= MaxSide;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"BoatSizeRule.IsPlausible({width}x{height}): returns {plausible}");
        }

        return plausible;
    }

    /// The boat chest size from what a chest says in its fields and in its inventory. Some mods change one, some the
    /// other, and a shrink would never show if the bigger of the two always won: so per side, the one that changed
    /// since the last read wins; both changed (or a first read) the bigger wins; none changed keeps the last answer.
    internal static SlotSize Pick((SlotSize Fields, SlotSize Inventory, SlotSize Result)? before, SlotSize fields,
        SlotSize inventory)
    {
        SlotSize picked;
        if (before == null)
        {
            picked = new SlotSize(Math.Max(fields.Width, inventory.Width), Math.Max(fields.Height, inventory.Height));
        }
        else
        {
            (SlotSize pf, SlotSize pi, SlotSize pr) = before.Value;
            picked = new SlotSize(Side(pf.Width, pi.Width, pr.Width, fields.Width, inventory.Width),
                Side(pf.Height, pi.Height, pr.Height, fields.Height, inventory.Height));
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"BoatSizeRule.Pick(fields {fields.Width}x{fields.Height}, inventory " +
                            $"{inventory.Width}x{inventory.Height}, first {before == null}): returns " +
                            $"{picked.Width}x{picked.Height}");
        }

        return picked;
    }

    private static int Side(int oldField, int oldInventory, int oldResult, int field, int inventory)
    {
        bool fieldMoved = field != oldField;
        bool inventoryMoved = inventory != oldInventory;
        int side = oldResult;
        if (fieldMoved && inventoryMoved)
        {
            side = Math.Max(field, inventory);
        }
        else if (fieldMoved)
        {
            side = field;
        }
        else if (inventoryMoved)
        {
            side = inventory;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"BoatSizeRule.Side(field {oldField} to {field}, inventory {oldInventory} to " +
                            $"{inventory}, last answer {oldResult}): returns {side}");
        }

        return side;
    }

    /// The file text of the reported sizes, sorted by prefab hash.
    internal static string Format(IReadOnlyDictionary<int, SlotSize> sizes)
    {
        var text = new StringBuilder();
        foreach (KeyValuePair<int, SlotSize> pair in sizes.OrderBy(p => p.Key))
        {
            text.Append(pair.Key.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(pair.Value.Width.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(pair.Value.Height.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"BoatSizeRule.Format({sizes.Count} sizes): returns {text.Length} characters");
        }

        return text.ToString();
    }

    /// The sizes in a file text; lines that are not hash,width,height with a believable size are counted in bad.
    internal static Dictionary<int, SlotSize> Parse(string text, out int bad)
    {
        var sizes = new Dictionary<int, SlotSize>();
        bad = 0;
        foreach (string line in (text ?? string.Empty).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0))
        {
            string[] part = line.Split(',');
            if (part.Length == 3 &&
                int.TryParse(part[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int hash) &&
                int.TryParse(part[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int width) &&
                int.TryParse(part[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int height) &&
                IsPlausible(width, height))
            {
                sizes[hash] = new SlotSize(width, height);
            }
            else
            {
                bad++;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"BoatSizeRule.Parse: returns {sizes.Count} sizes, {bad} bad lines");
        }

        return sizes;
    }
}
