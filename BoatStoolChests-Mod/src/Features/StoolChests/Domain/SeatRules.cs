// SeatRules.cs - pure rule: which seat of a boat a seated player is on, from the player's position on the ship.

using System.Collections.Generic;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     Idea S1 (D-022): a seated player's ZDO links to the ship and holds the seat position on the ship. The seat is
///     the nearest stool or mast seat within <see cref="MaxDistance" />. Pure: positions are plain floats.
/// </summary>
internal static class SeatRules
{
    internal const float MaxDistance = 0.75f;
    internal const int None = -1;
    internal const int Mast = -2;

    /// The stool index (0 based), <see cref="Mast" />
    /// or <see cref="None" />
    /// for the position on the ship.
    internal static int Pick(Point at, IReadOnlyList<Point> stools, IReadOnlyList<Point> masts)
    {
        int seat = None;
        float best = MaxDistance * MaxDistance;
        for (int i = 0; i < stools.Count; i++)
        {
            float d = at.DistanceSquared(stools[i]);
            if (d <= best)
            {
                best = d;
                seat = i;
            }
        }

        foreach (Point mast in masts)
        {
            float d = at.DistanceSquared(mast);
            if (d <= best)
            {
                best = d;
                seat = Mast;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SeatRules.Pick(at={at}, stools={stools.Count}, masts={masts.Count}): returns {seat}");
        }

        return seat;
    }
}

/// <summary>A position on the ship (local to the ship root), without Unity types.</summary>
public readonly struct Point
{
    public Point(float x, float y, float z)
    {
        X = x;
        Y = y;
        Z = z;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"Point({x}, {y}, {z})");
        }
    }

    public float X { get; }
    public float Y { get; }
    public float Z { get; }

    /// The squared distance to the other point.
    public float DistanceSquared(Point other)
    {
        float dx = X - other.X;
        float dy = Y - other.Y;
        float dz = Z - other.Z;
        float d = dx * dx + dy * dy + dz * dz;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"Point.DistanceSquared({this}, {other}): returns {d}");
        }

        return d;
    }

    public override string ToString()
    {
        string text = $"({X:F2}, {Y:F2}, {Z:F2})";
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"Point.ToString: returns {text}");
        }

        return text;
    }
}
