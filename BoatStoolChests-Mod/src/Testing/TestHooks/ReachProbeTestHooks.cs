// ReachProbeTestHooks.cs - DrakesTestLab hook: how far every seat of the boats is from the boat chest.

using System.Linq;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Finding for D-022 / D-023: a seated player must reach the boat chest with the normal interact range (5 m from
///     the eye) and stay within the inventory's auto-close distance (4 m from the player). Reads the boat prefabs only.
/// </summary>
internal static class ReachProbeTestHooks
{
    /// "Karve: s4.8/4.5 ..." per seat: eye to chest centre / seat to chest centre.
    [TestHook("BoatStoolChests.reach.boats")]
    private static string Boats()
    {
        string result = string.Join(" | ", BoatIdentity.SupportedBoatNames.Select(Describe));
        ModLog.Verbose($"ReachProbeTestHooks.Boats: returns {result}");
        return result;
    }

    private static string Describe(string name)
    {
        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(name) : null;
        Container chest = prefab != null ? prefab.GetComponentInChildren<Container>(true) : null;
        string text = $"{name}: no prefab or chest";
        if (chest != null)
        {
            Vector3 near = chest.transform.position;
            string seats = string.Join(" ", prefab.GetComponentsInChildren<Chair>(true).Select(c =>
            {
                Vector3 feet = (c.m_attachPoint != null ? c.m_attachPoint : c.transform).position;
                Vector3 eye = feet + Vector3.up * 1.6f;
                string seat = c.m_name == "$piece_stool" ? "s" : c.name;
                return $"{seat}{Vector3.Distance(eye, near):F1}/{Vector3.Distance(feet, near):F1}";
            }));
            text = $"{name}: {seats}";
        }

        ModLog.Verbose($"ReachProbeTestHooks.Describe: returns {text}");
        return text;
    }
}
