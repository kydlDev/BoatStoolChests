// GameClock.cs - the game-side clock (Unity Time.time) handed to the pure code.

using KydlCore.Core;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>Game-side clock for pure code: Unity's Time.time (seconds since the game started).</summary>
internal sealed class GameClock : IClock
{
    public float Now => Time.time;
}
