// ChestSize.cs - pure rule of a stool chest's size: the boat chest's size, but at least 5x2; never grown for items.

using System;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     Size of a stool chest (decisions D-016, D-029): at least a vanilla wood chest (5x2); a boat chest bigger than
///     that is followed: its rows as they are (always full rows), its columns up to 8 (user, 2026-12-17). This mod
///     never adds a cell to fit more items. Pure: no Unity / Valheim types (unit-tested in
///     tests/Unit/ChestSizeTests.cs).
/// </summary>
internal static class ChestSize
{
    internal const int MinWidth = 5;
    internal const int MinHeight = 2;
    internal const int MaxWidth = 8;

    /// Columns of a stool chest for a boat chest this wide.
    internal static int Width(int boatChestWidth)
    {
        int width = Math.Min(MaxWidth, Math.Max(MinWidth, boatChestWidth));
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ChestSize.Width(boatChestWidth={boatChestWidth}): returns {width}");
        }

        return width;
    }

    /// Rows of a stool chest for a boat chest this high.
    internal static int Height(int boatChestHeight)
    {
        int height = Math.Max(MinHeight, boatChestHeight);
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ChestSize.Height(boatChestHeight={boatChestHeight}): returns {height}");
        }

        return height;
    }
}
