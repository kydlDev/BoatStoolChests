// BoatIdentity.cs - game side of a boat's identity: which ships get stool chests, their id and their stools.

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     Reads and writes what identifies a boat and its stools in the game. The boat id is kept in the ship's own ZDO,
///     so it is saved with the ship, survives zone unloads and relogs and goes away only with the ship. The rules (id
///     format, stool order) are in <see cref="ChestKey" />.
/// </summary>
internal static class BoatIdentity
{
    internal const string StoolName = "$piece_stool";

    private static readonly string[] SupportedBoats = { "Karve", "VikingShip", "VikingShip_Ashlands" };

    /// True for the boats that get stool chests (D-004): Karve, Longship and the Ashlands longship.
    internal static bool IsSupportedBoat(ZNetView ship)
    {
        string prefab = ship != null && ship.IsValid() ? Utils.GetPrefabName(ship.gameObject) : string.Empty;
        bool supported = SupportedBoats.Contains(prefab);
        ModLog.Verbose($"BoatIdentity.IsSupportedBoat: prefab={prefab}, returns {supported}");
        return supported;
    }

    /// The boat's id, made from the ship's ZDO id. Empty when the ship is not valid or not a supported boat.
    internal static string GetBoatId(ZNetView ship)
    {
        string id = string.Empty;
        if (IsSupportedBoat(ship))
        {
            ZDOID uid = ship.GetZDO().m_uid;
            id = ChestKey.BoatIdFromZdoid(uid.UserID, uid.ID);
        }

        ModLog.Verbose($"BoatIdentity.GetBoatId: returns id={id}");
        return id;
    }

    /// The boat's stools in stable order: the list index is the stool index of the chest key.
    internal static List<Chair> GetStools(GameObject ship)
    {
        var ordered = new List<Chair>();
        if (ship != null)
        {
            var found = ship.GetComponentsInChildren<Chair>(true).Where(c => c.m_name == StoolName).ToList();
            int[][] paths = found.Select(c => PathFrom(ship.transform, c.transform)).ToArray();
            int[] indexes = ChestKey.StableIndexes(paths);
            var slots = new Chair[found.Count];
            for (int i = 0; i < found.Count; i++)
            {
                slots[indexes[i]] = found[i];
            }

            ordered.AddRange(slots);
        }

        ModLog.Verbose(
            $"BoatIdentity.GetStools: ship={(ship != null ? ship.name : "<none>")}, returns {ordered.Count}");
        return ordered;
    }

    private static int[] PathFrom(Transform root, Transform child)
    {
        var path = new List<int>();
        for (Transform t = child; t != null && t != root; t = t.parent)
        {
            path.Add(t.GetSiblingIndex());
        }

        path.Reverse();
        ModLog.Verbose($"BoatIdentity.PathFrom: child={child.name}, returns {string.Join("/", path)}");
        return path.ToArray();
    }
}
