// BoatIdTestHooks.cs - DrakesTestLab hooks for the boat id and the stool order (T-007).

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>Hooks that ask the real ship what its boat id and stools are.</summary>
internal static class BoatIdTestHooks
{
    private static string _remembered = string.Empty;

    /// Keeps the ship's id for a later comparison (across a relog): "remembered".
    [TestHook("BoatStoolChests.boat.remember")]
    private static string Remember(GameObject ship)
    {
        _remembered = BoatIdentity.GetOrCreateBoatId(ship != null ? ship.GetComponent<ZNetView>() : null);
        return ChestKey.IsValidBoatId(_remembered) ? "remembered" : "FAIL: no id";
    }

    /// "same" when the ship's id equals the remembered one, else "different".
    [TestHook("BoatStoolChests.boat.sameAsRemembered")]
    private static string SameAsRemembered(GameObject ship)
    {
        string id = BoatIdentity.GetOrCreateBoatId(ship != null ? ship.GetComponent<ZNetView>() : null);
        return id == _remembered && ChestKey.IsValidBoatId(id) ? "same" : "different";
    }

    /// The boat id of the ship: "id " + 32 hex digits, or "none".
    [TestHook("BoatStoolChests.boat.id")]
    private static string Id(GameObject ship)
    {
        string id = BoatIdentity.GetOrCreateBoatId(ship != null ? ship.GetComponent<ZNetView>() : null);
        ModLog.Verbose($"BoatIdTestHooks.Id: id={id}");
        return ChestKey.IsValidBoatId(id) ? "id " + id : "none";
    }

    /// The key of the chest of one stool, or "none": "id#2".
    [TestHook("BoatStoolChests.boat.key")]
    private static string Key(GameObject ship, int stoolIndex)
    {
        string id = BoatIdentity.GetOrCreateBoatId(ship != null ? ship.GetComponent<ZNetView>() : null);
        int stools = BoatIdentity.GetStools(ship).Count;
        return ChestKey.IsValidBoatId(id) && stoolIndex >= 0 && stoolIndex < stools
            ? ChestKey.Format(id, stoolIndex)
            : "none";
    }

    /// How many stools the stable list holds: "stools 3".
    [TestHook("BoatStoolChests.boat.stools")]
    private static string Stools(GameObject ship)
    {
        return $"stools {BoatIdentity.GetStools(ship).Count}";
    }

    /// Stools, mast seats and the smallest distance between two stools (the seat rule picks the nearest one): "stools
    /// 17, masts 1, nearest 0.62 m".
    [TestHook("BoatStoolChests.boat.layout")]
    private static string Layout(GameObject ship)
    {
        List<Chair> stools = BoatIdentity.GetStools(ship);
        int masts = ship != null
            ? ship.GetComponentsInChildren<Chair>(true).Count(c => c.m_name != BoatIdentity.StoolName)
            : 0;
        float nearest = stools.Count < 2 ? 0f : float.MaxValue;
        for (int a = 0; a < stools.Count; a++)
        {
            for (int b = a + 1; b < stools.Count; b++)
            {
                nearest = Mathf.Min(nearest,
                    Vector3.Distance(stools[a].transform.position, stools[b].transform.position));
            }
        }

        string result =
            $"stools {stools.Count}, masts {masts}, nearest {nearest.ToString("0.00", CultureInfo.InvariantCulture)} m";
        ModLog.Verbose($"BoatIdTestHooks.Layout: returns {result}");
        return result;
    }
}
