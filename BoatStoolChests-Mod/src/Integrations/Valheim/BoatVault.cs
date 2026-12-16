// BoatVault.cs - server: keeps the stool chests safe (journal snapshot, cargo crates when a ship is destroyed).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Core;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     T-024 for the slot storage of D-022. (1) When a supported ship ZDO is destroyed, the slots the boat chest does
///     not show go into floating cargo crates at the ship's position (the shown view drops the vanilla way, D-012). (2)
///     Every 60 s the server writes every ship's slots into the CSV journal (D-009 / D-019): key boatId#slot (0 boat
///     chest, k + 1 stool k). Rows of ships that are not seen are kept; the rows of a destroyed ship are removed after
///     its crates exist. The ships are collected over several frames (one prefab sector walk per frame).
/// </summary>
internal static class BoatVault
{
    private const float SnapshotEverySeconds = 60f;
    private static ZDOMan _attached;
    private static float _nextSnapshot;
    private static int _prefab;
    private static int _sector;
    private static readonly List<ZDO> Found = new();
    private static bool _collecting;

    /// Called every frame by SeatWatcher on the server: listens to destroyed ZDOs and runs the journal snapshot.
    internal static void Tick()
    {
        if (ZDOMan.instance != _attached)
        {
            Attach(ZDOMan.instance);
        }

        if (!_collecting && Time.time >= _nextSnapshot)
        {
            _collecting = true;
            _prefab = 0;
            _sector = 0;
            Found.Clear();
        }

        if (_collecting)
        {
            Collect();
        }

        if (ModLog.IsDue("BoatVault.Tick", RuleLog.DetailSeconds))
        {
            ModLog.Every("BoatVault.Tick", RuleLog.DetailSeconds,
                $"BoatVault.Tick: collecting {_collecting}, prefab {_prefab}, {Found.Count} ships found");
        }
    }

    /// Asks for the next snapshot now (test hooks).
    internal static void SnapshotSoon()
    {
        _nextSnapshot = 0f;
        ModLog.Verbose($"BoatVault.SnapshotSoon: next snapshot at {_nextSnapshot}");
    }

    private static void Attach(ZDOMan man)
    {
        if (_attached != null)
        {
            _attached.m_onZDODestroyed -= OnDestroyed;
        }

        _attached = man;
        if (man != null)
        {
            man.m_onZDODestroyed += OnDestroyed;
        }

        ModLog.Verbose($"BoatVault.Attach: listening {man != null}");
    }

    private static void Collect()
    {
        string[] names = BoatIdentity.SupportedBoatNames;
        if (_prefab < names.Length)
        {
            if (ZDOMan.instance.GetAllZDOsWithPrefabIterative(names[_prefab], Found, ref _sector))
            {
                _prefab++;
                _sector = 0;
            }
        }
        else
        {
            _collecting = false;
            _nextSnapshot = Time.time + SnapshotEverySeconds;
            Snapshot(Found.ToList());
        }

        ModLog.Every("BoatVault.Collect", RuleLog.DetailSeconds,
            $"BoatVault.Collect: prefab {_prefab}, sector {_sector}, {Found.Count} ships");
    }

    /// Writes the slots of the ships into the journal; true when the file was written.
    internal static bool Snapshot(IReadOnlyList<ZDO> ships)
    {
        var journal = JournalFile.Load().ToDictionary(c => c.Key);
        int rows = 0;
        foreach (ZDO ship in ships)
        {
            ShipLayout layout = VanillaChestViews.LayoutOf(ship);
            string boatId = layout != null ? BoatIdentity.EnsureBoatId(ship) : string.Empty;
            if (boatId.Length > 0)
            {
                List<List<ItemDrop.ItemData>> slots = BoatSlots.ReadAll(ship, layout.Sizes);
                for (int s = 0; s < slots.Count; s++)
                {
                    string key = ChestKey.Format(boatId, s);
                    journal[key] = ToJournal(key, slots[s], layout.Sizes[s]);
                    rows++;
                }
            }
        }

        bool saved = JournalFile.Save(journal.Values.ToList());
        ModLog.Verbose($"BoatVault.Snapshot: {ships.Count} ships, {rows} chests written, returns {saved}");
        return saved;
    }

    private static JournalChest ToJournal(string key, List<ItemDrop.ItemData> items, SlotSize size)
    {
        byte[] bytes = BoatSlots.Layout(items, new[] { size })[0];
        var cells = BoatSlots.Read(bytes).Select(i => new JournalItem(i.m_gridPos.x, i.m_gridPos.y,
            i.m_dropPrefab != null ? i.m_dropPrefab.name : i.m_shared.m_name, i.m_stack, i.m_quality,
            i.m_variant)).ToList();
        var chest = new JournalChest(key, size.Width, size.Height, bytes, cells);
        ModLog.Verbose($"BoatVault.ToJournal: {key}, returns {cells.Count} cells");
        return chest;
    }

    /// A ZDO is destroyed (server): a supported ship's hidden slots become cargo crates, then its journal rows go.
    private static void OnDestroyed(ZDO zdo)
    {
        int crates = 0;
        ShipLayout layout = ZNet.instance != null && ZNet.instance.IsServer() ? VanillaChestViews.LayoutOf(zdo) : null;
        if (layout != null)
        {
            List<(int Slot, byte[] Bytes, SlotSize Size)> hidden = BoatSlots.Hidden(zdo, layout.Sizes);
            if (hidden.Count > 0)
            {
                crates = CrateDropper.Drop(zdo.GetPosition(),
                    hidden.Select(h => (h.Bytes, h.Size.Width, h.Size.Height)).ToList());
            }

            string boatId = zdo.GetString(BoatIdentity.BoatIdHash, string.Empty);
            if (ChestKey.IsValidBoatId(boatId))
            {
                var kept = JournalFile.Load()
                    .Where(c => !(ChestKey.TryParse(c.Key, out string id, out _) && id == boatId)).ToList();
                JournalFile.Save(kept);
            }

            ModLog.State("ship destroyed", "afloat", "gone", $"{hidden.Count} hidden chests into {crates} crates");
        }

        if (layout != null || ModLog.IsDue("BoatVault.OnDestroyed", RuleLog.DetailSeconds))
        {
            ModLog.Every("BoatVault.OnDestroyed", RuleLog.DetailSeconds,
                $"BoatVault.OnDestroyed: ZDO {zdo.m_uid}, ship {layout != null}, {crates} crates");
        }
    }
}
