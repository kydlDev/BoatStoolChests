// JournalFormat.cs - pure text format of the chest journal: one chest per block, saved item data plus readable lines.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     One item cell of a chest as the journal lists it (readable audit line; the saved blob is the truth).
/// </summary>
public readonly struct JournalItem
{
    public JournalItem(int x, int y, string prefab, int stack, int quality, int variant)
    {
        X = x;
        Y = y;
        Prefab = prefab;
        Stack = stack;
        Quality = quality;
        Variant = variant;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"JournalItem(x={x}, y={y}, prefab={prefab}, stack={stack}, quality={quality}, " +
                            $"variant={variant})");
        }
    }

    public int X { get; }
    public int Y { get; }
    public string Prefab { get; }
    public int Stack { get; }
    public int Quality { get; }
    public int Variant { get; }
}

/// <summary>
///     One chest in the journal: its key, its size, the game's saved item data and the readable item list.
/// </summary>
public sealed class JournalChest
{
    public JournalChest(string key, int width, int height, byte[] items, IReadOnlyList<JournalItem> cells,
        string world = "")
    {
        Key = key;
        World = world ?? string.Empty;
        Width = width;
        Height = height;
        Items = items;
        Cells = cells;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"JournalChest(key={key}, size={width}x{height}, bytes={items.Length}, cells={cells.Count}, " +
                $"world={RuleLog.Shown(world)})");
        }
    }

    public string Key { get; }

    /// The world the chest was recorded in (ZNet world uid as text); empty for rows written before the column existed.
    public string World { get; }

    public int Width { get; }
    public int Height { get; }

    /// The game's own saved item data (Inventory.Save): every item with its cell, also the ones a console cannot see.
    public byte[] Items { get; }

    public IReadOnlyList<JournalItem> Cells { get; }
}

/// <summary>
///     CSV format of the journal (decisions D-009, D-019). One table with the columns
///     kind,key,width,height,x,y,prefab,stack,quality,variant,data,world. A "chest" row holds the key, the size and the
///     game's saved item data (base64); an "item" row after it holds one cell (key, x, y, prefab, stack, quality,
///     variant), so a spreadsheet shows what every chest holds. The first row names the columns; rows of another kind
///     and lines starting with # are ignored. No value contains a comma. Pure: unit-tested in
///     tests/Unit/JournalFormatTests.cs.
/// </summary>
internal static class JournalFormat
{
    internal const string Header = "kind,key,width,height,x,y,prefab,stack,quality,variant,data,world";

    /// Columns every row has; the world column after them is optional so older journals still load.
    private const int Columns = 11;

    private const int WorldColumn = 11;

    internal static string Serialize(IReadOnlyList<JournalChest> chests)
    {
        var text = new StringBuilder();
        text.Append(Header).Append('\n');
        foreach (JournalChest chest in chests)
        {
            text.Append("chest,").Append(chest.Key).Append(',').Append(chest.Width).Append(',').Append(chest.Height)
                .Append(",,,,,,,").Append(Convert.ToBase64String(chest.Items)).Append(',').Append(chest.World)
                .Append('\n');
            foreach (JournalItem item in chest.Cells)
            {
                text.Append("item,").Append(chest.Key).Append(",,,").Append(item.X).Append(',').Append(item.Y)
                    .Append(',').Append(item.Prefab).Append(',').Append(item.Stack).Append(',').Append(item.Quality)
                    .Append(',').Append(item.Variant).Append(',').Append(',').Append(chest.World).Append('\n');
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"JournalFormat.Serialize(chests={chests.Count}): returns {text.Length} characters");
        }

        return text.ToString();
    }

    /// Reads a journal text. A chest line that cannot be read is skipped and counted in bad.
    internal static List<JournalChest> Parse(string text, out int bad)
    {
        var chests = new List<JournalChest>();
        var cells = new List<JournalItem>();
        string key = null;
        // Stryker disable once String : only read after a chest line has set it
        string world = string.Empty;
        int width = 0, height = 0;
        byte[] items = null;
        bad = 0;
        // Stryker disable once String : a missing text holds no chest line either way
        foreach (string raw in (text ?? string.Empty).Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            string[] part = line.Split(',');
            if (part[0] == "chest")
            {
                Flush(chests, key, width, height, items, cells, world);
                cells = new List<JournalItem>();
                key = null;
                items = null;
                world = part.Length > WorldColumn ? part[WorldColumn] : string.Empty;
                if (!TryChest(part, out key, out width, out height, out items))
                {
                    bad++;
                    key = null;
                }
            }
            else if (part[0] == "item" && key != null && part.Length > 1 && part[1] == key &&
                     TryItem(part, out JournalItem item))
            {
                cells.Add(item);
            }
        }

        Flush(chests, key, width, height, items, cells, world);
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"JournalFormat.Parse(length={text?.Length ?? 0}): returns {chests.Count} chests, bad={bad}");
        }

        return chests;
    }

    private static void Flush(List<JournalChest> chests, string key, int width, int height, byte[] items,
        List<JournalItem> cells, string world)
    {
        // Stryker disable once Logical : key and items are always set or cleared together
        bool added = key != null && items != null;
        if (added)
        {
            chests.Add(new JournalChest(key, width, height, items, cells, world));
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"JournalFormat.Flush(key={RuleLog.Shown(key)}, cells={cells.Count}): added {added}");
        }
    }

    private static bool TryChest(string[] part, out string key, out int width, out int height, out byte[] items)
    {
        key = null;
        width = 0;
        height = 0;
        items = null;
        bool ok = part.Length >= Columns && part.Length <= Columns + 1 && ChestKey.TryParse(part[1], out _, out _) &&
                  Int(part[2], out width) &&
                  Int(part[3], out height) && width > 0 && height > 0;
        if (ok)
        {
            try
            {
                items = Convert.FromBase64String(part[10]);
                key = part[1];
            }
            catch (FormatException e)
            {
                ok = false;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"JournalFormat.TryChest: caught {e.GetType().Name} - {e.Message}");
                }
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"JournalFormat.TryChest(key={RuleLog.Shown(part.Length > 1 ? part[1] : null)}): " +
                            $"returns {ok}");
        }

        return ok;
    }

    private static bool TryItem(string[] part, out JournalItem item)
    {
        item = default;
        int x = 0, y = 0, stack = 0, quality = 0, variant = 0;
        bool ok = part.Length >= Columns && part.Length <= Columns + 1 && Int(part[4], out x) && Int(part[5], out y) &&
                  Int(part[7], out stack) &&
                  Int(part[8], out quality) && Int(part[9], out variant);
        if (ok)
        {
            item = new JournalItem(x, y, part[6], stack, quality, variant);
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"JournalFormat.TryItem(parts={part.Length}): returns {ok}");
        }

        return ok;
    }

    private static bool Int(string text, out int value)
    {
        bool ok = int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"JournalFormat.Int(text={RuleLog.Shown(text)}): returns {ok}");
        }

        return ok;
    }
}
