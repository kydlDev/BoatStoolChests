// SnapshotNames.cs - pure rule: names of the journal snapshots and which old ones go (D-032).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     A snapshot is the journal as it was at one world save: journal-(world)-(UTC stamp).csv. The stamp sorts by time,
///     so the newest names of a world are kept and the rest of that world go. Pure.
/// </summary>
internal static class SnapshotNames
{
    internal static string Stamp(DateTime utc)
    {
        string stamp = utc.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SnapshotNames.Stamp: returns {stamp}");
        }

        return stamp;
    }

    internal static string FileName(long world, string stamp)
    {
        string name = Prefix(world) + stamp + ".csv";
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SnapshotNames.FileName(world={world}, stamp={stamp}): returns {name}");
        }

        return name;
    }

    /// The names of this world's snapshots beyond the newest keep ones; other files are never listed.
    internal static List<string> Expired(IEnumerable<string> names, long world, int keep)
    {
        string prefix = Prefix(world);
        var expired = names.Where(n => n.StartsWith(prefix, StringComparison.Ordinal) &&
                                       n.EndsWith(".csv", StringComparison.Ordinal))
            .OrderByDescending(n => n, StringComparer.Ordinal).Skip(Math.Max(0, keep)).ToList();
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SnapshotNames.Expired(world={world}, keep={keep}): returns {expired.Count} names");
        }

        return expired;
    }

    private static string Prefix(long world)
    {
        string prefix = "journal-" + world.ToString(CultureInfo.InvariantCulture) + "-";
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SnapshotNames.Prefix(world={world}): returns {prefix}");
        }

        return prefix;
    }
}
