// BoatIdTestHooks.cs - DrakesTestLab hooks for the boat id and the stool order (T-007).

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
}
