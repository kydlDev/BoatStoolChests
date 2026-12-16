// CrateDropper.cs - puts the contents of a destroyed boat's chests into cargo crates that float where the boat was.

using System.Collections.Generic;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     Decision D-012: when a boat is gone its chests must not take the items with them. The items are packed into
///     vanilla cargo crates (created as ZDOs, so they exist even where nobody is near) at the boat's last position.
/// </summary>
internal static class CrateDropper
{
    internal const string CratePrefab = "CargoCrate";

    private const float Spread = 1.2f;
    internal static readonly int CrateMarkHash = "BoatStoolChests_crate".GetStableHashCode();

    /// Packs the saved inventories (bytes, width, height) into crates around the position; returns how many crates.
    internal static int Drop(Vector3 position, IReadOnlyList<(byte[] Bytes, int Width, int Height)> inventories)
    {
        int made = 0;
        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(CratePrefab) : null;
        Container template = prefab != null ? prefab.GetComponent<Container>() : null;
        if (template != null)
        {
            var crates = new List<Inventory>();
            foreach ((byte[] bytes, int width, int height) in inventories)
            {
                var source = new Inventory("source", null, Mathf.Max(width, 8), Mathf.Max(height, 8));
                source.Load(new ZPackage(bytes));
                foreach (ItemDrop.ItemData item in source.GetAllItems())
                {
                    bool placed = crates.Count > 0 && crates[crates.Count - 1].AddItem(item);
                    if (!placed)
                    {
                        var crate = new Inventory("crate", null, template.m_width, template.m_height);
                        crates.Add(crate);
                        crate.AddItem(item);
                    }
                }
            }

            int hash = CratePrefab.GetStableHashCode();
            foreach (Inventory crate in crates)
            {
                Vector3 at = RestingPoint(position + Vector3.right * (Spread * made));
                ZDO zdo = ZDOMan.instance.CreateNewZDO(at, hash);
                zdo.SetPrefab(hash);
                zdo.Persistent = true;
                zdo.Set(CrateMarkHash, 1);
                var package = new ZPackage();
                crate.Save(package);
                zdo.Set(ZDOVars.s_items, package.GetArray());
                made++;
            }
        }

        ModLog.Verbose($"CrateDropper.Drop: {inventories.Count} inventories at {position}, returns {made} crates");
        return made;
    }

    /// Where a crate rests at this spot: on the ground, or on the water surface where water is higher (the crate's
    /// pivot is its bottom). A crate made from a ZDO starts asleep with gravity off until its owner is settled, so it
    /// must not be placed in the air: on land it would hang there, at sea Floating wakes it.
    internal static Vector3 RestingPoint(Vector3 spot)
    {
        float ground = ZoneSystem.instance != null ? ZoneSystem.instance.GetGroundHeight(spot) : spot.y;
        float rest = Mathf.Max(ground, Floating.GetLiquidLevel(spot)) + 0.02f;
        var point = new Vector3(spot.x, rest, spot.z);
        ModLog.Verbose($"CrateDropper.RestingPoint: spot {spot}, ground {ground:F2}, returns {point}");
        return point;
    }
}
