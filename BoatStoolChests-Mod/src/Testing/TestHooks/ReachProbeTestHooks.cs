// ReachProbeTestHooks.cs - DrakesTestLab hook: how far every seat of the boats is from the boat chest.

using System.Linq;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Finding for D-022: a seated player must reach the boat chest with the normal interact range (5 m from the eye).
///     Reads the boat prefabs only, so no ship has to be spawned.
/// </summary>
internal static class ReachProbeTestHooks
{
    /// "Karve: seat 1.2 1.9 2.0 mast 1.0 | ..." distances from every seat (plus 1.6 m eye height) to the chest.
    [TestHook("BoatStoolChests.reach.boats")]
    private static string Boats()
    {
        string result = string.Join(" | ", Integrations.Valheim.BoatIdentity.SupportedBoatNames.Select(Describe));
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
            Vector3 target = chest.transform.position;
            string seats = string.Join(" ", prefab.GetComponentsInChildren<Chair>(true).Select(c =>
            {
                Vector3 eye = (c.m_attachPoint != null ? c.m_attachPoint : c.transform).position + Vector3.up * 1.6f;
                Vector3 near = target;
                Vector3 feet = (c.m_attachPoint != null ? c.m_attachPoint : c.transform).position;
                return $"{(c.m_name == "$piece_stool" ? "s" : c.name)}{Vector3.Distance(eye, near):F1}/{Vector3.Distance(feet, near):F1}";
            }));
            text = $"{name}: {seats}";
        }

        ModLog.Verbose($"ReachProbeTestHooks.Describe: returns {text}");
        return text;
    }
}
