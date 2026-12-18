// StoolChestSize.cs - game side of the stool chest size: reads the boat chest, saves and reads the size in a chest ZDO.

using System.Collections.Generic;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     The size the stool chests of one ship get (D-016): the ship's own chest, read live so another mod that enlarges
///     it is followed. The pure rule is ChestSize.
/// </summary>
internal static class StoolChestSize
{
    private const string ShipChestName = "piece_chest";

    /// What each boat chest said at the last read: its fields, its inventory and the size picked from them.
    private static readonly Dictionary<int, (SlotSize Fields, SlotSize Inventory, SlotSize Result)> Seen = new();

    /// The width and height of the ship's own chest, 0x0 when it has none (a ship without a chest).
    internal static Vector2i ReadBoatChest(GameObject ship)
    {
        Container boatChest = ship != null ? FindBoatChest(ship) : null;
        // some mods change the chest's fields, others only its inventory: BoatSizeRule.Pick tells which one moved
        Inventory inventory = boatChest != null ? boatChest.GetInventory() : null;
        var size = new Vector2i(0, 0);
        if (boatChest != null)
        {
            var fields = new SlotSize(boatChest.m_width, boatChest.m_height);
            var held = new SlotSize(inventory?.GetWidth() ?? 0, inventory?.GetHeight() ?? 0);
            int id = boatChest.GetInstanceID();
            (SlotSize, SlotSize, SlotSize)? before = null;
            if (Seen.TryGetValue(id, out (SlotSize Fields, SlotSize Inventory, SlotSize Result) last))
            {
                before = (last.Fields, last.Inventory, last.Result);
            }

            SlotSize picked = BoatSizeRule.Pick(before, fields, held);
            Seen[id] = (fields, held, picked);
            size = new Vector2i(picked.Width, picked.Height);
        }

        ModLog.Verbose($"StoolChestSize.ReadBoatChest: ship={(ship != null ? ship.name : "<none>")}, fields " +
                       $"{boatChest?.m_width}x{boatChest?.m_height}, inventory {inventory?.GetWidth()}x" +
                       $"{inventory?.GetHeight()}, returns {size}");
        return size;
    }

    /// The size a new stool chest of this ship gets.
    internal static Vector2i ForShip(GameObject ship)
    {
        Vector2i boat = ReadBoatChest(ship);
        var size = new Vector2i(ChestSize.Width(boat.x), ChestSize.Height(boat.y));
        ModLog.Verbose($"StoolChestSize.ForShip: boat chest {boat}, returns {size}");
        return size;
    }

    private static Container FindBoatChest(GameObject ship)
    {
        Container found = null;
        foreach (Container c in ship.GetComponentsInChildren<Container>(true))
        {
            if (c.name.StartsWith(ShipChestName) && found == null)
            {
                found = c;
            }
        }

        ModLog.Verbose(
            $"StoolChestSize.FindBoatChest: ship={ship.name}, returns {(found != null ? found.name : "none")}");
        return found;
    }
}
