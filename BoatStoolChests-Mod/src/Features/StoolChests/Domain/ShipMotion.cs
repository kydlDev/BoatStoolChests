// ShipMotion.cs - pure rule that decides when a ship's chests are stowed and when they are placed (D-015, D-018).

using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>Where a ship's chests are: in the world at the stools, or stowed in the journal.</summary>
public enum ChestState
{
    Stowed,
    Placed
}

/// <summary>
///     Decides from the ship's horizontal speed when its chests are stowed and placed. A moving ship stows them; they
///     come back once the ship has been still for a few seconds. A ship the mod has not seen yet starts stowed. Pure:
///     no Unity / Valheim types (unit-tested in tests/Unit/ShipMotionTests.cs).
/// </summary>
internal static class ShipMotion
{
    /// Above this horizontal speed (m/s) a ship is sailing: its chests are stowed.
    internal const float MoveSpeed = 0.5f;

    /// Below this horizontal speed (m/s) a ship counts as still (waves make a moored ship drift a little).
    internal const float StillSpeed = 0.15f;

    /// Seconds a ship has to be still before its chests are placed.
    internal const float StillSeconds = 3f;

    /// Metres the stools may drift away from where the chests were placed before they are stowed again.
    internal const float DriftLimit = 1f;

    /// The seconds the ship has now been still: grows while it is slower than StillSpeed, otherwise starts again.
    internal static float StillFor(float stillFor, float speed, float deltaSeconds)
    {
        float result = speed < StillSpeed ? stillFor + deltaSeconds : 0f;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ShipMotion.StillFor(stillFor={stillFor}, speed={speed}, dt={deltaSeconds}): " +
                            $"returns {result}");
        }

        return result;
    }

    /// The state the chests should be in now.
    internal static ChestState Decide(ChestState current, float speed, float stillFor, float driftMeters)
    {
        ChestState next = current;
        if (current == ChestState.Placed && (speed > MoveSpeed || driftMeters > DriftLimit))
        {
            next = ChestState.Stowed;
        }
        else if (current == ChestState.Stowed && stillFor >= StillSeconds)
        {
            next = ChestState.Placed;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ShipMotion.Decide(current={current}, speed={speed}, stillFor={stillFor}, " +
                            $"drift={driftMeters}): " +
                            $"returns {next}");
        }

        return next;
    }
}
