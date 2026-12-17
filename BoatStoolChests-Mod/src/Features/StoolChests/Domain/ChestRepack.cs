// ChestRepack.cs - pure rule that tidies a chest when it is closed: merge partial stacks, then fill from the top left.

using System;
using System.Collections.Generic;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     One stack in a chest as the repack rule sees it: what it is, how many, and how many fit on a stack.
/// </summary>
public readonly struct RepackItem
{
    public RepackItem(string prefab, int stack, int quality, int variant, int maxStack, string data = "")
    {
        Data = data;
        Prefab = prefab;
        Stack = stack;
        Quality = quality;
        Variant = variant;
        MaxStack = maxStack;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RepackItem(prefab={prefab}, stack={stack}, quality={quality}, variant={variant}, " +
                            $"maxStack={maxStack})");
        }
    }

    public string Prefab { get; }
    public int Stack { get; }
    public int Quality { get; }
    public int Variant { get; }
    public int MaxStack { get; }

    /// Everything else that makes two stacks different (world level, durability, crafter, mod data).
    public string Data { get; }
}

/// <summary>A stack after the repack: which input stack it continues, its new size and its new cell.</summary>
public readonly struct RepackPlace
{
    public RepackPlace(int source, int stack, int x, int y)
    {
        Source = source;
        Stack = stack;
        X = x;
        Y = y;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RepackPlace(source={source}, stack={stack}, x={x}, y={y})");
        }
    }

    public int Source { get; }
    public int Stack { get; }
    public int X { get; }
    public int Y { get; }
}

/// <summary>
///     Decision D-010: when a chest is closed, stacks of the same item (same quality, variant and item data) are merged
///     until every stack is full except the last one, unstackable items are never merged, and everything moves to the
///     top left in reading order. The input is in reading order (row by row). Pure: no Unity / Valheim types.
/// </summary>
internal static class ChestRepack
{
    /// The new stacks and cells. Items that would not fit (never the case, the count only shrinks) are dropped from the
    /// result, so the caller compares the totals.
    internal static List<RepackPlace> Plan(IReadOnlyList<RepackItem> items, int width, int height)
    {
        var result = new List<RepackPlace>();
        var done = new HashSet<int>();
        int cells = Math.Max(0, width) * Math.Max(0, height);
        for (int i = 0; i < items.Count; i++)
        {
            if (!done.Contains(i))
            {
                Place(items, i, done, result, width, cells);
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ChestRepack.Plan(items={items.Count}, {width}x{height}): returns {result.Count} stacks");
        }

        return result;
    }

    /// Puts the kind that starts at item first into the result: one stack each, or all of the kind as full stacks.
    private static void Place(IReadOnlyList<RepackItem> items, int first, HashSet<int> done, List<RepackPlace> result,
        int width, int cells)
    {
        RepackItem item = items[first];
        done.Add(first);
        int total = item.Stack;
        for (int j = first + 1; item.MaxStack > 1 && j < items.Count; j++)
        {
            if (!done.Contains(j) && SameKind(item, items[j]))
            {
                done.Add(j);
                total += items[j].Stack;
            }
        }

        int most = item.MaxStack > 1 ? item.MaxStack : Math.Max(1, total);
        for (; total > 0; total -= Math.Min(total, most))
        {
            Add(result, first, Math.Min(total, most), width, cells);
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ChestRepack.Place(first={first}): kinds done {done.Count}");
        }
    }

    private static void Add(List<RepackPlace> result, int source, int stack, int width, int cells)
    {
        int index = result.Count;
        bool fits = index < cells;
        if (fits)
        {
            result.Add(new RepackPlace(source, stack, index % width, index / width));
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ChestRepack.Add(source={source}, stack={stack}, index={index}): fits {fits}");
        }
    }

    private static bool SameKind(RepackItem a, RepackItem b)
    {
        bool same = a.Prefab == b.Prefab && a.Quality == b.Quality && a.Variant == b.Variant &&
                    a.Data == b.Data;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ChestRepack.SameKind({a.Prefab}, {b.Prefab}): returns {same}");
        }

        return same;
    }
}
