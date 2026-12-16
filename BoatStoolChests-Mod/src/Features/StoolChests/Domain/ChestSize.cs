// ChestSize.cs - pure rule of a stool chest's size: it follows the boat chest, never smaller than a wood chest.

using System;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     Size of a stool chest (decision D-016): at least a vanilla wood chest (5x2), otherwise the size of the boat's
///     own chest, at most 8 columns. Pure: no Unity / Valheim types (unit-tested in tests/Unit/ChestSizeTests.cs).
/// </summary>
internal static class ChestSize
{
    internal const int MinWidth = 5;
    internal const int MinHeight = 2;
    internal const int MaxWidth = 8;

    /// Columns of a stool chest for a boat chest this wide.
    internal static int Width(int boatChestWidth)
    {
        int width = Math.Max(MinWidth, Math.Min(MaxWidth, boatChestWidth));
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
