// CrateProbeTestHooks.cs - DrakesTestLab hooks for the crate probe: can a cargo crate ride on a ship?

using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Finding hooks for decision D-020: a cargo crate is created as a child of the ship, then the ship sails; the
///     report says whether the crate stayed where it was on the deck and how the game syncs it (parent link in the
///     ZDO).
/// </summary>
internal static class CrateProbeTestHooks
{
    private static GameObject _crate;
    private static Vector3 _localStart;

    /// Creates a cargo crate on the deck as a child of the ship: "attached, parent True, kinematic True".
    [TestHook("BoatStoolChests.crate.attach")]
    private static string Attach(GameObject ship)
    {
        string result;
        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("CargoCrate") : null;
        if (ship == null || prefab == null)
        {
            result = "FAIL: no ship or no CargoCrate prefab";
        }
        else
        {
            Vector3 at = ship.transform.position + Vector3.up * 1.5f;
            _crate = Object.Instantiate(prefab, at, ship.transform.rotation, ship.transform);
            Rigidbody body = _crate.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = true;
            }

            _localStart = ship.transform.InverseTransformPoint(_crate.transform.position);
            ZNetView view = _crate.GetComponent<ZNetView>();
            result = $"attached, parent {_crate.transform.parent == ship.transform}, " +
                     $"kinematic {body != null && body.isKinematic}, view {view != null && view.GetZDO() != null}";
        }

        ModLog.Verbose($"CrateProbeTestHooks.Attach: returns {result}");
        return result;
    }

    /// How far the crate is from its deck spot and what the ZDO says: "drift 0.00 m, zdoParent True, zdoGap 0.00 m".
    [TestHook("BoatStoolChests.crate.follow")]
    private static string Follow(GameObject ship)
    {
        string result;
        if (_crate == null || ship == null)
        {
            result = "FAIL: no crate";
        }
        else
        {
            Vector3 expected = ship.transform.TransformPoint(_localStart);
            float drift = Vector3.Distance(expected, _crate.transform.position);
            ZDO zdo = _crate.GetComponent<ZNetView>()?.GetZDO();
            ZDO parentZdo = ship.GetComponent<ZNetView>()?.GetZDO();
            bool parentLink = zdo != null && parentZdo != null &&
                              zdo.GetConnectionZDOID(ZDOExtraData.ConnectionType.SyncTransform) == parentZdo.m_uid;
            float zdoGap = zdo != null ? Vector3.Distance(zdo.GetPosition(), _crate.transform.position) : -1f;
            result = $"drift {drift:F2} m, zdoParent {parentLink}, zdoGap {zdoGap:F2} m";
        }

        ModLog.Verbose($"CrateProbeTestHooks.Follow: returns {result}");
        return result;
    }

    /// Removes the probe crate again: "crate removed".
    [TestHook("BoatStoolChests.crate.remove")]
    private static string Remove()
    {
        if (_crate != null)
        {
            ZNetView view = _crate.GetComponent<ZNetView>();
            if (view != null && view.GetZDO() != null)
            {
                view.ClaimOwnership();
                ZNetScene.instance.Destroy(_crate);
            }
        }

        _crate = null;
        ModLog.Verbose("CrateProbeTestHooks.Remove: returns crate removed");
        return "crate removed";
    }
}
