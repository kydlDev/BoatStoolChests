// OverviewLayout.cs - pure rule: where the chests sit in the mast overview window (one block of rows per chest).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     D-027 stage C: the mast overview is one window whose grid holds every chest of the boat, boat chest first, one
///     block of rows per chest, no gap. A chest that holds more rows than its size (the game keeps rows beyond the
///     height, D-008) gets those rows. Pure: no Unity / Valheim types.
/// </summary>
public sealed class OverviewLayout
{
    private readonly List<int> _offsets = new();
    private readonly List<int> _rows = new();

    /// One entry per chest (index = slot): the rows it needs, at least its height.
    public OverviewLayout(IReadOnlyList<int> rows, int width)
    {
        int offset = 0;
        foreach (int count in rows)
        {
            _offsets.Add(offset);
            _rows.Add(count < 1 ? 1 : count);
            offset += _rows[_rows.Count - 1];
        }

        Width = width < 1 ? 1 : width;
        TotalRows = offset;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"OverviewLayout(chests={rows.Count}, width={width}): {TotalRows} rows");
        }
    }

    /// The columns of the window.
    public int Width { get; }

    /// The rows of the window.
    public int TotalRows { get; }

    /// The number of chests.
    public int Count => _rows.Count;

    /// The first row of the chest.
    public int Offset(int slot)
    {
        int offset = _offsets[slot];
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"OverviewLayout.Offset(slot={slot}): returns {offset}");
        }

        return offset;
    }

    /// The rows of the chest.
    public int Rows(int slot)
    {
        int rows = _rows[slot];
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"OverviewLayout.Rows(slot={slot}): returns {rows}");
        }

        return rows;
    }

    /// The chest that owns the row of the window (-1 when the row is outside); its row is returned in
    /// <paramref name="localRow" />
    /// .
    public int Locate(int row, out int localRow)
    {
        int slot = -1;
        localRow = 0;
        for (int s = 0; s < _rows.Count && slot < 0; s++)
        {
            if (row >= _offsets[s] && row < _offsets[s] + _rows[s])
            {
                slot = s;
                localRow = row - _offsets[s];
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"OverviewLayout.Locate(row={row}): returns slot {slot}, local row {localRow}");
        }

        return slot;
    }

    /// True when the chest needs more rows than the window has for it (the window must be built again).
    public bool Outgrown(int slot, int neededRows)
    {
        bool outgrown = neededRows > _rows[slot];
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"OverviewLayout.Outgrown(slot={slot}, needed={neededRows}): returns {outgrown}");
        }

        return outgrown;
    }

    /// The widest chest decides the window's width.
    public static int WidthOf(IEnumerable<int> widths)
    {
        int width = widths.DefaultIfEmpty(1).Max();
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"OverviewLayout.WidthOf: returns {width}");
        }

        return width;
    }
}
