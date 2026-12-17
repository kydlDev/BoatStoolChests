// StoolChestSize.cs - game side of the stool chest size: reads the boat chest, saves and reads the size in a chest ZDO.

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

    /// The width and height of the ship's own chest, 0x0 when it has none (a ship without a chest).
    internal static Vector2i ReadBoatChest(GameObject ship)
    {
        Container boatChest = ship != null ? FindBoatChest(ship) : null;
        // some mods change the chest's fields, others only its inventory: the bigger of the two counts
        Inventory inventory = boatChest != null ? boatChest.GetInventory() : null;
        Vector2i size = boatChest != null
            ? new Vector2i(Mathf.Max(boatChest.m_width, inventory?.GetWidth() ?? 0),
                Mathf.Max(boatChest.m_height, inventory?.GetHeight() ?? 0))
            : new Vector2i(0, 0);
        ModLog.Verbose($"StoolChestSize.ReadBoatChest: ship={(ship != null ? ship.name : "<none>")}, returns {size}");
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
