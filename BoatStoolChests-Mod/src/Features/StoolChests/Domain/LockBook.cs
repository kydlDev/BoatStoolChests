// LockBook.cs - pure rule: which player holds which chest of which boat (D-027, one editor per chest).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     D-027: a player with the mod opens a stool chest in a window of their own. The server lets one player at a time
///     hold a chest (slot 0 boat chest, k + 1 stool k of a boat). Holding a chest means that nobody else may open it,
///     neither in a window nor through the vanilla boat chest view. Pure: no Unity / Valheim types.
/// </summary>
public sealed class LockBook
{
    /// Nobody.
    public const long NoHolder = 0;

    /// The view number of the mast overview (BoatSlots.ShowsMast).
    public const int MastView = -1;

    private readonly Dictionary<(string Ship, int Slot), long> _holders = new();

    /// True when any chest is held.
    public bool HasAny => _holders.Count > 0;

    /// The holder of the chest, or
    /// <see cref="NoHolder" />
    /// .
    public long HolderOf(string ship, int slot)
    {
        long holder = _holders.TryGetValue((ship, slot), out long found) ? found : NoHolder;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LockBook.HolderOf(ship={ship}, slot={slot}): returns {holder}");
        }

        return holder;
    }

    /// True when the player holds the chest after the call: free chests are taken, a chest the player holds stays
    /// theirs, a chest held by someone else is refused.
    public bool TryAcquire(string ship, int slot, long player)
    {
        long holder = HolderOf(ship, slot);
        bool ok = holder == NoHolder || holder == player;
        if (ok)
        {
            _holders[(ship, slot)] = player;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LockBook.TryAcquire(ship={ship}, slot={slot}, player={player}): returns {ok}");
        }

        return ok;
    }

    /// Lets go of one chest the player holds; false when the player did not hold it.
    public bool Release(string ship, int slot, long player)
    {
        bool held = HolderOf(ship, slot) == player;
        if (held)
        {
            _holders.Remove((ship, slot));
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LockBook.Release(ship={ship}, slot={slot}, player={player}): returns {held}");
        }

        return held;
    }

    /// Lets go of every chest of the boat that the player holds; returns the slots that were freed.
    public List<int> ReleaseShip(string ship, long player)
    {
        var freed = _holders.Where(h => h.Key.Ship == ship && h.Value == player).Select(h => h.Key.Slot)
            .OrderBy(s => s).ToList();
        foreach (int slot in freed)
        {
            _holders.Remove((ship, slot));
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LockBook.ReleaseShip(ship={ship}, player={player}): returns {freed.Count} freed");
        }

        return freed;
    }

    /// Lets go of everything the players that are no longer connected held; returns the freed (boat, slot) pairs.
    public List<(string Ship, int Slot)> ReleaseGone(ICollection<long> connected)
    {
        var freed = _holders.Where(h => !connected.Contains(h.Value)).Select(h => h.Key)
            .ToList();
        foreach ((string Ship, int Slot) key in freed)
        {
            _holders.Remove(key);
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LockBook.ReleaseGone(connected={connected.Count}): returns {freed.Count} freed");
        }

        return freed;
    }

    /// True when somebody holds the chest, or (slot -1, the mast overview) any chest of the boat; the player is
    /// excluded so a holder is not blocked by their own lock.
    public bool Blocks(string ship, int slot, long except)
    {
        bool blocked = _holders.Any(h => h.Key.Ship == ship && h.Value != except &&
                                         (slot == MastView || h.Key.Slot == slot));
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LockBook.Blocks(ship={ship}, slot={slot}, except={except}): returns {blocked}");
        }

        return blocked;
    }

    /// Forgets every lock (a new world).
    public void Clear()
    {
        int count = _holders.Count;
        _holders.Clear();
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LockBook.Clear: {count} locks removed");
        }
    }
}
