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

    internal static readonly int BoatIdHash = "BoatStoolChests_boatId".GetStableHashCode();

    /// The prefab names of the boats that get stool chests.
    internal static readonly string[] SupportedBoatNames = { "Karve", "VikingShip", "VikingShip_Ashlands" };

    /// True for the boats that get stool chests (D-004): Karve, Longship and the Ashlands longship.
    internal static bool IsSupportedBoat(ZNetView ship)
    {
        string prefab = ship != null && ship.IsValid() ? Utils.GetPrefabName(ship.gameObject) : string.Empty;
        bool supported = SupportedBoatNames.Contains(prefab);
        ModLog.Verbose($"BoatIdentity.IsSupportedBoat: prefab={prefab}, returns {supported}");
        return supported;
    }

    /// The boat's id; the owner creates it when the ship has none. Empty when the ship is not valid, not supported or
    /// has no id yet and this game does not own it.
    internal static string GetOrCreateBoatId(ZNetView ship)
    {
        string id = string.Empty;
        if (IsSupportedBoat(ship))
        {
            ZDO zdo = ship.GetZDO();
            id = zdo.GetString(BoatIdHash, string.Empty);
            if (!ChestKey.IsValidBoatId(id))
            {
                id = string.Empty;
                if (ship.IsOwner())
                {
                    id = ChestKey.NewBoatId();
                    zdo.Set(BoatIdHash, id);
                    ModLog.State("boat id", "none", id, $"new id for {Utils.GetPrefabName(ship.gameObject)}");
                }
                else
                {
                    ModLog.Verbose($"BoatIdentity.GetOrCreateBoatId: ship {ship.name} has no id, not owner");
                }
            }
        }

        ModLog.Verbose($"BoatIdentity.GetOrCreateBoatId: returns id={id}");
        return id;
    }

    /// The id of the ship ZDO; when it has none the SERVER claims the ZDO for a moment, writes a new id and lets go
    /// (the game hands server owned ZDOs back to a player nearby). Empty when the claim did not give this game the ZDO.
    internal static string EnsureBoatId(ZDO zdo)
    {
        string id = zdo.GetString(BoatIdHash, string.Empty);
        if (!ChestKey.IsValidBoatId(id))
        {
            id = string.Empty;
            if (!zdo.IsOwner())
            {
                zdo.SetOwner(ZDOMan.GetSessionID());
            }

            if (zdo.IsOwner())
            {
                id = ChestKey.NewBoatId();
                zdo.Set(BoatIdHash, id);
                ModLog.State("boat id", "none", id, "written by the server after a short ownership claim");
            }
        }

        ModLog.Verbose($"BoatIdentity.EnsureBoatId: ZDO {zdo.m_uid}, returns id={id}");
        return id;
    }

    /// Position and rotation of every stool relative to the ship root, in stable stool order. Works on the prefab, so
    /// the server needs no ship object in the world.
    internal static List<(Vector3 Position, Quaternion Rotation)> GetStoolOffsets(GameObject prefab)
    {
        var offsets = new List<(Vector3, Quaternion)>();
        foreach (Chair stool in GetStools(prefab))
        {
            Transform root = prefab.transform;
            offsets.Add((root.InverseTransformPoint(stool.transform.position),
                Quaternion.Inverse(root.rotation) * stool.transform.rotation));
        }

        ModLog.Verbose($"BoatIdentity.GetStoolOffsets: prefab={prefab.name}, returns {offsets.Count} offsets");
        return offsets;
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
