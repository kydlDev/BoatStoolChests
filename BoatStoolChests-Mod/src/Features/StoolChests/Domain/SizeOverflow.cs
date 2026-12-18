// SizeOverflow.cs - pure rule: which stacks of a chest no longer have a cell when the chest gets smaller.

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     Decision D-040 (user, 2026-12-18): when the stool chests shrink (the size stops following the boat chest), what
///     does not fit the smaller grid is moved into cargo crates, never deleted. The stacks are merged and laid out as
///     the chest is tidied (ChestRepack), so the stacks that overflow are the ones after the last cell. Pure: no Unity
///     / Valheim types.
/// </summary>
internal static class SizeOverflow
{
    /// The merged stacks (source item, stack, cell) that sit beyond the last row of a width x height chest.
    internal static List<RepackPlace> Beyond(IReadOnlyList<RepackItem> items, int width, int height)
    {
        int cells = System.Math.Max(0, width) * System.Math.Max(0, height);
        int room = System.Math.Max(items.Count, cells);
        List<RepackPlace> laid = ChestRepack.Plan(items, System.Math.Max(1, width), System.Math.Max(1, room));
        List<RepackPlace> beyond = laid.Skip(cells).ToList();
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SizeOverflow.Beyond(items={items.Count}, {width}x{height}): returns {beyond.Count}");
        }

        return beyond;
    }
}
