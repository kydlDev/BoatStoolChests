// ChestKey.cs - pure rules of a stool chest's identity: boat id + stool index, and the stable order of a boat's stools.

using System;
using System.Collections.Generic;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     Identity of a stool chest (decision D-006): the unique id of its boat plus the index of its stool. The index is
///     the stool's place in the boat's prefab hierarchy, so it is the same in every world and after every reload. Pure:
///     no Unity / Valheim types (unit-tested in tests/Unit/ChestKeyTests.cs).
/// </summary>
internal static class ChestKey
{
    internal const char Separator = '#';
    internal const int BoatIdLength = 32;

    /// "boatId#index", the key the journal and the registry use.
    internal static string Format(string boatId, int stoolIndex)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ChestKey.Format(boatId={RuleLog.Shown(boatId)}, stoolIndex={stoolIndex})");
        }

        return boatId + Separator + stoolIndex;
    }

    /// True for a boat id made by BoatIdFromZdoid: 32 lower case hex digits.
    internal static bool IsValidBoatId(string boatId)
    {
        bool valid = boatId != null && boatId.Length == BoatIdLength;
        for (int i = 0; valid && i < boatId.Length; i++)
        {
            char c = boatId[i];
            valid = c is >= '0' and <= '9' or >= 'a' and <= 'f';
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ChestKey.IsValidBoatId(boatId={RuleLog.Shown(boatId)}): returns {valid}");
        }

        return valid;
    }

    /// The boat id of a ship: its ZDO id (user id and counter, 16 hex digits each). It is unique, saved with the ship
    /// and the same in every session; the server needs no write access to the ship to know it.
    internal static string BoatIdFromZdoid(long userId, uint id)
    {
        string boatId = $"{(ulong)userId:x16}{id:x16}";
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ChestKey.BoatIdFromZdoid(userId={userId}, id={id}): returns {boatId}");
        }

        return boatId;
    }

    /// Splits "boatId#index"; false for anything else (a bad id, no separator, a negative or non-numeric index).
    internal static bool TryParse(string key, out string boatId, out int stoolIndex)
    {
        boatId = null;
        stoolIndex = -1;
        int at = key?.LastIndexOf(Separator) ?? -1;
        bool ok = at > 0 && int.TryParse(key.Substring(at + 1), out stoolIndex) && stoolIndex >= 0 &&
                  IsValidBoatId(key.Substring(0, at));
        if (ok)
        {
            boatId = key.Substring(0, at);
        }
        else
        {
            stoolIndex = -1;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ChestKey.TryParse(key={RuleLog.Shown(key)}): returns {ok}");
        }

        return ok;
    }

    /// The order of stools: their hierarchy paths ("0/3/1" = child indexes from the boat down) compared number by
    /// number. Returns for each stool (in input order) its stable index. Equal paths cannot happen in a hierarchy.
    internal static int[] StableIndexes(IReadOnlyList<int[]> paths)
    {
        var order = new List<int>();
        for (int i = 0; i < paths.Count; i++)
        {
            order.Add(i);
        }

        order.Sort((a, b) => ComparePaths(paths[a], paths[b]));
        int[] indexes = new int[paths.Count];
        for (int rank = 0; rank < order.Count; rank++)
        {
            indexes[order[rank]] = rank;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ChestKey.StableIndexes(count={paths.Count}): returns {string.Join(",", indexes)}");
        }

        return indexes;
    }

    private static int ComparePaths(int[] a, int[] b)
    {
        int common = Math.Min(a.Length, b.Length);
        int result = a.Length.CompareTo(b.Length);
        for (int i = 0; i < common; i++)
        {
            if (a[i] != b[i])
            {
                result = a[i].CompareTo(b[i]);
                break;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"ChestKey.ComparePaths(a={string.Join("/", a)}, b={string.Join("/", b)}): returns {result}");
        }

        return result;
    }
}
