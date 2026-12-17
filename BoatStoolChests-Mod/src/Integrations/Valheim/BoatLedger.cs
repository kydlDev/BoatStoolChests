// BoatLedger.cs - server: the journal row of every chest is its last legitimate content (D-025).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Core;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-025. The chest the boat chest SHOWS (ZDOVars.s_items) may be changed by anyone: a player's chest window, a
///     crafting mod that pulls from nearby chests (AzuCraftyBoxes changes the inventory and calls Container.Save, no
///     window) or any other mod. Every change to it is legitimate; twice a second the server records it in the journal.
///     The HIDDEN chests (BoatStoolChests_* keys) are written only by this mod's server code, so a hidden chest that
///     holds less than its journal row lost items by a glitch: only those can be restored, and only up to what the
///     server last wrote. Before a view swap or a restore the shown view is recorded first.
/// </summary>
internal static class BoatLedger
{
    private static readonly Dictionary<ZDOID, int> ShownHash = new();

    /// A new world (or relog): ship ids of the old session are meaningless (their hash needs the old session's user
    /// table), so everything watched is forgotten.
    internal static void ResetForWorld()
    {
        int forgotten = ShownHash.Count;
        ShownHash.Clear();
        ChestTidier.ResetForWorld();
        ModLog.Verbose($"BoatLedger.ResetForWorld: {forgotten} ships forgotten");
    }

    /// The ship is watched from now on; a boat the journal does not know yet is recorded as it is.
    internal static void Track(ZDO ship)
    {
        if (!ShownHash.ContainsKey(ship.m_uid))
        {
            ShownHash[ship.m_uid] = Hash(ship.GetByteArray(ZDOVars.s_items));
            BoatHistory.Restore(ship);
            EnsureKnown(ship);
        }

        ModLog.Every($"BoatLedger.Track.{ship.m_uid}", RuleLog.DetailSeconds,
            $"BoatLedger.Track: ship {ship.m_uid}, {ShownHash.Count} ships watched");
    }

    /// Twice a second from SeatWatcher: a changed shown view (window, crafting mod, anything) is recorded.
    internal static void Poll()
    {
        int changed = 0;
        foreach (ZDOID id in ShownHash.Keys.ToList())
        {
            ZDO ship = ZDOMan.instance.GetZDO(id);
            if (ship == null)
            {
                ShownHash.Remove(id);
                continue;
            }

            ChestTidier.Watch(ship);
            int hash = Hash(ship.GetByteArray(ZDOVars.s_items));
            if (hash != ShownHash[id])
            {
                changed++;
                ShownHash[id] = hash;
                ConfirmShown(ship);
                StoolWindowServer.ShownChanged(ship);
            }
        }

        ModLog.Every("BoatLedger.Poll", RuleLog.DetailSeconds,
            $"BoatLedger.Poll: {ShownHash.Count} ships, {changed} shown views changed");
    }

    /// Records what the boat chest shows (one chest, or every chest for the mast overview) as legitimate.
    internal static void ConfirmShown(ZDO ship)
    {
        int shown = ship.GetInt(BoatSlots.ShownHash);
        IEnumerable<int> slots = shown == BoatSlots.ShowsMast ? null : new[] { shown };
        bool saved = Confirm(ship, slots);
        if (ShownHash.ContainsKey(ship.m_uid))
        {
            ShownHash[ship.m_uid] = Hash(ship.GetByteArray(ZDOVars.s_items));
        }

        ModLog.Verbose($"BoatLedger.ConfirmShown: ship {ship.m_uid}, shown {shown}, saved {saved}");
    }

    /// Writes the journal rows of the given slots (null = every slot) from the ship as it is now.
    internal static bool Confirm(ZDO ship, IEnumerable<int> slots)
    {
        ShipLayout layout = VanillaChestViews.LayoutOf(ship);
        string boatId = layout != null ? BoatIdentity.EnsureBoatId(ship) : string.Empty;
        bool saved = false;
        if (boatId.Length > 0)
        {
            var journal = JournalFile.Load().ToDictionary(c => c.Key);
            List<List<ItemDrop.ItemData>> now = BoatSlots.ReadAll(ship, layout.Sizes);
            foreach (int s in slots ?? Enumerable.Range(0, now.Count))
            {
                string key = ChestKey.Format(boatId, s);
                journal[key] = BoatVault.ToJournal(key, now[s], layout.Sizes[s]);
            }

            saved = JournalFile.Save(journal.Values.ToList());
        }

        ModLog.Verbose($"BoatLedger.Confirm: ship {ship.m_uid}, boat {boatId}, returns {saved}");
        return saved;
    }

    /// A boat without journal rows is recorded as it is (it was never seen, so nothing can be told about it).
    internal static void EnsureKnown(ZDO ship)
    {
        string boatId = ship.GetString(BoatIdentity.BoatIdHash, string.Empty);
        bool known = ChestKey.IsValidBoatId(boatId) && JournalFile.Load()
            .Any(c => ChestKey.TryParse(c.Key, out string id, out _) && id == boatId);
        if (!known)
        {
            Confirm(ship, null);
        }

        ModLog.Verbose($"BoatLedger.EnsureKnown: ship {ship.m_uid}, known before {known}");
    }

    /// The hidden chests that lost items (RestoreRule), with their journal content. The shown chest never counts.
    internal static List<(int Slot, List<ItemDrop.ItemData> Saved)> Glitched(ZDO ship)
    {
        var glitched = new List<(int, List<ItemDrop.ItemData>)>();
        ShipLayout layout = VanillaChestViews.LayoutOf(ship);
        string boatId = ship.GetString(BoatIdentity.BoatIdHash, string.Empty);
        int shown = ship.GetInt(BoatSlots.ShownHash);
        if (layout != null && ChestKey.IsValidBoatId(boatId) && shown != BoatSlots.ShowsMast)
        {
            var journal = JournalFile.Load().ToDictionary(c => c.Key);
            for (int s = 0; s < layout.Sizes.Count; s++)
            {
                if (s != shown && journal.TryGetValue(ChestKey.Format(boatId, s), out JournalChest row))
                {
                    List<ItemDrop.ItemData> hidden = BoatSlots.Read(ship.GetByteArray(BoatSlots.SlotHash(s)));
                    List<ItemDrop.ItemData> saved = BoatSlots.Read(row.Items);
                    if (RestoreRule.IsRestorable(Kinds(hidden), Kinds(saved)))
                    {
                        glitched.Add((s, saved));
                    }
                }
            }
        }

        ModLog.Verbose($"BoatLedger.Glitched: ship {ship.m_uid}, shown {shown}, returns {glitched.Count} slots");
        return glitched;
    }

    private static Dictionary<string, int> Kinds(IEnumerable<ItemDrop.ItemData> items)
    {
        var kinds = items.Select(BoatSlots.ToRepack)
            .GroupBy(i => $"{i.Prefab}|{i.Quality}|{i.Variant}").ToDictionary(g => g.Key, g => g.Sum(i => i.Stack));
        ModLog.Verbose($"BoatLedger.Kinds: returns {kinds.Count} kinds");
        return kinds;
    }

    private static int Hash(byte[] bytes)
    {
        unchecked
        {
            int hash = (int)2166136261;
            if (bytes != null)
            {
                foreach (byte b in bytes)
                {
                    hash = (hash ^ b) * 16777619;
                }
            }

            ModLog.Every("BoatLedger.Hash", RuleLog.DetailSeconds, $"BoatLedger.Hash: returns {hash}");
            return hash;
        }
    }
}
