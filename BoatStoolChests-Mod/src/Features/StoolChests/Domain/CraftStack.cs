// CraftStack.cs - pure rule: what disappeared from a chest copy that a crafting mod used (D-033).

using System;
using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>A kind of item (prefab, quality, variant) and how many of it. Pure.</summary>
internal readonly struct CraftStack
{
    internal CraftStack(string prefab, int quality, int variant, int amount)
    {
        Prefab = prefab;
        Quality = quality;
        Variant = variant;
        Amount = amount;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"CraftStack(prefab={prefab}, quality={quality}, variant={variant}, amount={amount})");
        }
    }

    internal string Prefab { get; }
    internal int Quality { get; }
    internal int Variant { get; }
    internal int Amount { get; }

    internal bool IsKind(string prefab, int quality, int variant)
    {
        bool same = string.Equals(Prefab, prefab, StringComparison.Ordinal) && Quality == quality && Variant == variant;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"CraftStack.IsKind({Prefab}, {prefab}): returns {same}");
        }

        return same;
    }

    /// One entry per kind with the summed amount.
    internal static List<CraftStack> Total(IEnumerable<CraftStack> stacks)
    {
        var totals = stacks.GroupBy(s => (s.Prefab, s.Quality, s.Variant))
            .Select(g => new CraftStack(g.Key.Prefab, g.Key.Quality, g.Key.Variant, g.Sum(s => s.Amount))).ToList();
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"CraftStack.Total: returns {totals.Count} kinds");
        }

        return totals;
    }

    /// What was there before and is not there now; things that were added do not count.
    internal static List<CraftStack> Missing(IReadOnlyList<CraftStack> before, IReadOnlyList<CraftStack> now)
    {
        var missing = new List<CraftStack>();
        foreach (CraftStack was in before)
        {
            int still = now.Where(n => n.IsKind(was.Prefab, was.Quality, was.Variant)).Sum(n => n.Amount);
            if (was.Amount > still)
            {
                missing.Add(new CraftStack(was.Prefab, was.Quality, was.Variant, was.Amount - still));
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"CraftStack.Missing: returns {missing.Count} kinds");
        }

        return missing;
    }
}
