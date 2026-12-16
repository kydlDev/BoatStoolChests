// StoolChestController.cs - the server side of the stool chests: places them at the stools, stows them while sailing.

using System.Collections.Generic;
using BoatStoolChests.Core;
using BoatStoolChests.Features.StoolChests.Domain;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Features.StoolChests.Infrastructure;

/// <summary>
///     Runs on the server (decisions D-015, D-018). It reads every supported ship's position from its ZDO, so it needs
///     no ship object and no ownership of the ship. A ship that stands still gets a chest ZDO per stool (the items come
///     from the journal); a ship that sails has them stowed: the items go into the journal and the chest ZDOs are
///     destroyed. The ZDO scan runs a chunk per frame, the way the game meant it, and starts again every few seconds.
/// </summary>
internal sealed class StoolChestController : MonoBehaviour
{
    internal const string ChestPrefab = "piece_chest_wood";

    private const float ScanEverySeconds = 2f;
    private const float SnapshotEverySeconds = 60f;
    private const float OpenCheckEverySeconds = 1f;
    private const int MissesBeforeGone = 3;
    internal static readonly int KeyHash = "BoatStoolChests_key".GetStableHashCode();
    private readonly Dictionary<string, ZDO> _chests = new();
    private readonly List<ZDO> _found = new();
    private readonly Dictionary<string, JournalChest> _journal = new();
    private readonly Dictionary<string, List<(Vector3 Position, Quaternion Rotation)>> _offsets = new();
    private readonly HashSet<string> _open = new();
    private readonly string[] _prefabs = BoatIdentity.SupportedBoatNames;

    private readonly Dictionary<ZDOID, ShipState> _ships = new();
    private bool _chestsIndexed;
    private float _nextOpenCheck;
    private float _nextScan;
    private float _nextSnapshot;
    private int _prefabIndex;
    private int _sector;
    private ZDOMan _world;

    internal static StoolChestController Instance { get; private set; }

    /// The journal as the controller holds it (test hooks read it).
    internal int JournalChests => _journal.Count;

    private void Awake()
    {
        Instance = this;
        foreach (JournalChest chest in JournalFile.Load())
        {
            _journal[chest.Key] = chest;
        }

        ModLog.Verbose($"StoolChestController.Awake: journal holds {_journal.Count} chests");
    }

    private void Update()
    {
        if (ModLog.IsDue("StoolChestController.Update", RuleLog.DetailSeconds))
        {
            ModLog.Every("StoolChestController.Update", RuleLog.DetailSeconds,
                $"StoolChestController.Update: {_ships.Count} ships, {_chests.Count} chests, " +
                $"journal {_journal.Count}, indexed {_chestsIndexed}");
        }

        bool ready = ZNet.instance != null && ZNet.instance.IsServer() && ZDOMan.instance != null &&
                     ZNetScene.instance != null;
        if (ready && !ReferenceEquals(_world, ZDOMan.instance))
        {
            ResetForNewWorld();
        }

        if (ready && Time.time >= _nextOpenCheck)
        {
            _nextOpenCheck = Time.time + OpenCheckEverySeconds;
            RepackClosed();
        }

        if (ready && Time.time >= _nextSnapshot)
        {
            _nextSnapshot = Time.time + SnapshotEverySeconds;
            Snapshot();
        }

        if (ready && Time.time >= _nextScan)
        {
            if (!_chestsIndexed)
            {
                _chestsIndexed = IndexChests();
            }
            else if (ScanChunk())
            {
                ProcessShips();
                _found.Clear();
                _prefabIndex++;
                _sector = 0;
                if (_prefabIndex >= _prefabs.Length)
                {
                    _prefabIndex = 0;
                    _nextScan = Time.time + ScanEverySeconds;
                }
            }
        }
    }

    private void OnDestroy()
    {
        Instance = null;
        ModLog.Verbose($"StoolChestController.OnDestroy: stopped, {_ships.Count} ships, {_chests.Count} chests known");
    }

    /// After a relog the ZDOs are new objects with new ids: forget every ZDO we hold and find the chests again.
    private void ResetForNewWorld()
    {
        int forgotten = _chests.Count;
        _ships.Clear();
        _chests.Clear();
        _found.Clear();
        _chestsIndexed = false;
        _prefabIndex = 0;
        _sector = 0;
        _world = ZDOMan.instance;
        ModLog.Verbose($"StoolChestController.ResetForNewWorld: {forgotten} chests forgotten, indexing again");
    }

    /// A chest that was open and is closed now gets re-packed (D-010) and its journal entry is refreshed.
    private void RepackClosed()
    {
        int repacked = 0;
        foreach (KeyValuePair<string, ZDO> pair in _chests)
        {
            bool open = pair.Value != null && pair.Value.IsValid() && pair.Value.GetBool(ZDOVars.s_inUse);
            if (open)
            {
                _open.Add(pair.Key);
            }
            else if (_open.Remove(pair.Key) && pair.Value != null && pair.Value.IsValid())
            {
                pair.Value.SetOwner(ZDOMan.GetSessionID());
                repacked += ChestRepacker.Apply(pair.Value) ? 1 : 0;
                _journal[pair.Key] = ToJournal(pair.Key, pair.Value);
                JournalFile.Save(new List<JournalChest>(_journal.Values));
            }
        }

        if (repacked > 0)
        {
            ModLog.Verbose($"StoolChestController.RepackClosed: returns {repacked} chests re-packed");
        }
    }

    /// Re-packs one chest right now as if it had just been closed (test hooks use it).
    internal bool RepackNow(string key)
    {
        bool changed = false;
        if (_chests.TryGetValue(key, out ZDO chest) && chest.IsValid())
        {
            chest.SetOwner(ZDOMan.GetSessionID());
            changed = ChestRepacker.Apply(chest);
            _journal[key] = ToJournal(key, chest);
        }

        ModLog.Verbose($"StoolChestController.RepackNow: {key}, returns {changed}");
        return changed;
    }

    /// Copies the contents of every placed chest into the journal file, so a crash loses at most a minute.
    internal bool Snapshot()
    {
        var gone = new List<string>();
        foreach (KeyValuePair<string, ZDO> pair in _chests)
        {
            if (pair.Value != null && pair.Value.IsValid())
            {
                _journal[pair.Key] = ToJournal(pair.Key, pair.Value);
            }
            else
            {
                gone.Add(pair.Key);
            }
        }

        foreach (string key in gone)
        {
            _chests.Remove(key);
        }

        bool saved = _chests.Count == 0 || JournalFile.Save(new List<JournalChest>(_journal.Values));
        ModLog.Verbose($"StoolChestController.Snapshot: {_chests.Count} chests, {gone.Count} gone, returns {saved}");
        return saved;
    }

    /// Finds the chests that already exist in the world (a restart keeps them) by their key.
    private bool IndexChests()
    {
        bool done = ZDOMan.instance.GetAllZDOsWithPrefabIterative(ChestPrefab, _found, ref _sector);
        if (done)
        {
            foreach (ZDO zdo in _found)
            {
                string key = zdo.GetString(KeyHash, string.Empty);
                if (key.Length > 0)
                {
                    _chests[key] = zdo;
                }
            }

            _found.Clear();
            _sector = 0;
        }

        ModLog.Verbose($"StoolChestController.IndexChests: {_chests.Count} stool chests exist, returns {done}");
        return done;
    }

    private bool ScanChunk()
    {
        bool done = ZDOMan.instance.GetAllZDOsWithPrefabIterative(_prefabs[_prefabIndex], _found, ref _sector);
        ModLog.Verbose(
            $"StoolChestController.ScanChunk: {_prefabs[_prefabIndex]}, {_found.Count} found, returns {done}");
        return done;
    }

    private void ProcessShips()
    {
        string prefabName = _prefabs[_prefabIndex];
        GameObject prefab = ZNetScene.instance.GetPrefab(prefabName);
        if (prefab != null)
        {
            if (!_offsets.TryGetValue(prefabName, out List<(Vector3 Position, Quaternion Rotation)> offsets))
            {
                offsets = BoatIdentity.GetStoolOffsets(prefab);
                _offsets[prefabName] = offsets;
            }

            var seen = new HashSet<ZDOID>();
            foreach (ZDO ship in _found)
            {
                seen.Add(ship.m_uid);
                Step(ship, prefab, offsets);
            }

            CheckGone(prefabName, seen);
        }

        ModLog.Verbose($"StoolChestController.ProcessShips: {prefabName} - {_found.Count} ships");
    }

    private void Step(ZDO ship, GameObject prefab, List<(Vector3 Position, Quaternion Rotation)> offsets)
    {
        string prefabName = prefab.name;
        Vector3 position = ship.GetPosition();
        if (!_ships.TryGetValue(ship.m_uid, out ShipState state))
        {
            state = new ShipState { LastPosition = position, LastTime = Time.time, PrefabName = prefabName };
            string id = ship.GetString(BoatIdentity.BoatIdHash, string.Empty);
            bool adopted = id.Length > 0 && _chests.ContainsKey(ChestKey.Format(id, 0));
            state.State = adopted ? ChestState.Placed : ChestState.Stowed;
            state.PlacedStool = StoolWorld(ship, offsets, 0).Position;
            _ships[ship.m_uid] = state;
            ModLog.State($"ship {ship.m_uid}", "unknown", state.State.ToString(),
                adopted ? "chests exist" : "new ship");
        }
        else
        {
            state.Missed = 0;
            float dt = Mathf.Max(0.01f, Time.time - state.LastTime);
            Vector3 moved = position - state.LastPosition;
            moved.y = 0f;
            float speed = moved.magnitude / dt;
            state.Speed = speed;
            state.LastPosition = position;
            state.LastTime = Time.time;
            state.StillFor = ShipMotion.StillFor(state.StillFor, speed, dt);
            float drift = state.State == ChestState.Placed && offsets.Count > 0
                ? Vector3.Distance(StoolWorld(ship, offsets, 0).Position, state.PlacedStool)
                : 0f;
            ChestState next = ShipMotion.Decide(state.State, speed, state.StillFor, drift);
            if (next != state.State)
            {
                ModLog.State($"ship {ship.m_uid}", state.State.ToString(), next.ToString(),
                    $"speed {speed:0.##} m/s, still {state.StillFor:0.#} s, drift {drift:0.##} m");
                bool changed = next == ChestState.Placed ? Place(ship, prefab, offsets, state) : Stow(ship, offsets);
                if (changed)
                {
                    state.State = next;
                }
            }
        }

        state.BoatId = ship.GetString(BoatIdentity.BoatIdHash, string.Empty);
        if (ModLog.IsDue("StoolChestController.Ship", RuleLog.DetailSeconds))
        {
            ModLog.Every("StoolChestController.Ship", RuleLog.DetailSeconds,
                $"StoolChestController.Step: ship {ship.m_uid} {state.State}, speed {state.Speed:0.00} m/s, " +
                $"still {state.StillFor:0.#} s");
        }
    }

    /// A ship that a full scan does not find three times in a row is destroyed (ZDOs of unloaded ships are found too).
    private void CheckGone(string prefabName, HashSet<ZDOID> seen)
    {
        var gone = new List<ZDOID>();
        foreach (KeyValuePair<ZDOID, ShipState> pair in _ships)
        {
            if (pair.Value.PrefabName == prefabName && !seen.Contains(pair.Key))
            {
                pair.Value.Missed++;
                if (pair.Value.Missed >= MissesBeforeGone)
                {
                    gone.Add(pair.Key);
                }
            }
        }

        foreach (ZDOID id in gone)
        {
            ShipGone(id, _ships[id]);
        }

        if (gone.Count > 0)
        {
            ModLog.Verbose($"StoolChestController.CheckGone: {prefabName}, returns {gone.Count} ships gone");
        }
    }

    /// The boat is destroyed: its chest contents (placed or stowed) go into floating cargo crates, then the chests and
    /// the journal entries are removed.
    private void ShipGone(ZDOID id, ShipState state)
    {
        var inventories = new List<(byte[] Bytes, int Width, int Height)>();
        string prefix = state.BoatId + ChestKey.Separator;
        var keys = new List<string>();
        foreach (string key in _journal.Keys)
        {
            keys.Add(key);
        }

        foreach (string key in _chests.Keys)
        {
            if (!keys.Contains(key))
            {
                keys.Add(key);
            }
        }

        foreach (string key in keys)
        {
            if (state.BoatId.Length > 0 && key.StartsWith(prefix))
            {
                if (_chests.TryGetValue(key, out ZDO chest) && chest.IsValid())
                {
                    _journal[key] = ToJournal(key, chest);
                }

                if (_journal.TryGetValue(key, out JournalChest saved))
                {
                    inventories.Add((saved.Items, saved.Width, saved.Height));
                }
            }
        }

        int crates = inventories.Count > 0 ? CrateDropper.Drop(state.LastPosition, inventories) : 0;
        if (inventories.Count == 0 || crates > 0)
        {
            Remove(state.BoatId, id);
            foreach (string key in keys.FindAll(k => state.BoatId.Length > 0 && k.StartsWith(prefix)))
            {
                _journal.Remove(key);
            }

            JournalFile.Save(new List<JournalChest>(_journal.Values));
        }

        ModLog.Verbose($"StoolChestController.ShipGone: ship {id}, boat {state.BoatId}, {inventories.Count} chests, " +
                       $"returns {crates} crates");
    }

    private static (Vector3 Position, Quaternion Rotation) StoolWorld(ZDO ship,
        List<(Vector3 Position, Quaternion Rotation)> offsets, int index)
    {
        Quaternion rotation = ship.GetRotation();
        return index < offsets.Count
            ? (ship.GetPosition() + rotation * offsets[index].Position, rotation * offsets[index].Rotation)
            : (ship.GetPosition(), rotation);
    }

    private bool Place(ZDO ship, GameObject prefab, List<(Vector3 Position, Quaternion Rotation)> offsets,
        ShipState state)
    {
        string id = BoatIdentity.EnsureBoatId(ship);
        bool placed = id.Length > 0;
        if (placed)
        {
            Vector2i size = StoolChestSize.ForShip(prefab);
            int prefabHash = ChestPrefab.GetStableHashCode();
            for (int i = 0; i < offsets.Count; i++)
            {
                string key = ChestKey.Format(id, i);
                if (!_chests.ContainsKey(key))
                {
                    (Vector3 position, Quaternion rotation) = StoolWorld(ship, offsets, i);
                    ZDO chest = ZDOMan.instance.CreateNewZDO(position + Vector3.up * 0.1f, prefabHash);
                    chest.SetPrefab(prefabHash);
                    chest.SetRotation(rotation);
                    chest.Persistent = true;
                    chest.Set(KeyHash, key);
                    StoolChestSize.Write(chest, size);
                    chest.Set(ZDOVars.s_items,
                        _journal.TryGetValue(key, out JournalChest saved) ? saved.Items : Empty(size));
                    _chests[key] = chest;
                    ModLog.Verbose($"StoolChestController.Place: chest {key} at {position}, items " +
                                   $"{(saved != null ? saved.Cells.Count : 0)}");
                }
            }

            state.PlacedStool = StoolWorld(ship, offsets, 0).Position;
        }

        ModLog.Verbose($"StoolChestController.Place: ship {ship.m_uid}, returns {placed}");
        return placed;
    }

    private bool Stow(ZDO ship, List<(Vector3 Position, Quaternion Rotation)> offsets)
    {
        string id = ship.GetString(BoatIdentity.BoatIdHash, string.Empty);
        var stowed = new List<ZDO>();
        for (int i = 0; id.Length > 0 && i < offsets.Count; i++)
        {
            string key = ChestKey.Format(id, i);
            if (_chests.TryGetValue(key, out ZDO chest))
            {
                _journal[key] = ToJournal(key, chest);
                stowed.Add(chest);
            }
        }

        bool saved = JournalFile.Save(new List<JournalChest>(_journal.Values));
        if (saved)
        {
            foreach (ZDO chest in stowed)
            {
                chest.SetOwner(ZDOMan.GetSessionID());
                ZDOMan.instance.DestroyZDO(chest);
                _chests.Remove(chest.GetString(KeyHash, string.Empty));
            }
        }

        ModLog.Verbose($"StoolChestController.Stow: ship {ship.m_uid}, {stowed.Count} chests, journal saved " +
                       $"{saved}, returns {saved}");
        return saved;
    }

    private static byte[] Empty(Vector2i size)
    {
        var package = new ZPackage();
        new Inventory("empty", null, size.x, size.y).Save(package);
        byte[] bytes = package.GetArray();
        ModLog.Verbose($"StoolChestController.Empty: {size.x}x{size.y}, returns {bytes.Length} bytes");
        return bytes;
    }

    private static JournalChest ToJournal(string key, ZDO chest)
    {
        StoolChestSize.TryRead(chest, out int width, out int height);
        byte[] bytes = chest.GetByteArray(ZDOVars.s_items) ?? Empty(new Vector2i(width, height));
        var inventory = new Inventory("journal", null, Mathf.Max(width, 8), Mathf.Max(height, 1));
        inventory.Load(new ZPackage(bytes));
        var cells = new List<JournalItem>();
        foreach (ItemDrop.ItemData item in inventory.GetAllItems())
        {
            cells.Add(new JournalItem(item.m_gridPos.x, item.m_gridPos.y,
                item.m_dropPrefab != null ? item.m_dropPrefab.name : item.m_shared.m_name, item.m_stack,
                item.m_quality, item.m_variant));
        }

        ModLog.Verbose($"StoolChestController.ToJournal: {key} {width}x{height}, returns {cells.Count} cells");
        return new JournalChest(key, width, height, bytes, cells);
    }

    /// The chest ZDOs of a boat that exist now, by stool index (test hooks read it).
    internal int ChestsOf(string boatId)
    {
        int count = 0;
        foreach (string key in _chests.Keys)
        {
            count += key.StartsWith(boatId + ChestKey.Separator) ? 1 : 0;
        }

        ModLog.Verbose($"StoolChestController.ChestsOf: boat {boatId}, returns {count}");
        return count;
    }

    /// Destroys the chest ZDOs of a boat and forgets them and the ship (the boat is gone, or a test is cleaning up).
    internal int Remove(string boatId, ZDOID ship)
    {
        var keys = new List<string>();
        foreach (string key in _chests.Keys)
        {
            if (key.StartsWith(boatId + ChestKey.Separator))
            {
                keys.Add(key);
            }
        }

        foreach (string key in keys)
        {
            ZDO chest = _chests[key];
            chest.SetOwner(ZDOMan.GetSessionID());
            ZDOMan.instance.DestroyZDO(chest);
            _chests.Remove(key);
        }

        _ships.Remove(ship);
        ModLog.Verbose($"StoolChestController.Remove: boat {boatId}, returns {keys.Count} chests removed");
        return keys.Count;
    }

    private sealed class ShipState
    {
        internal string BoatId = string.Empty;
        internal Vector3 LastPosition;
        internal float LastTime;
        internal int Missed;
        internal Vector3 PlacedStool;
        internal string PrefabName = string.Empty;
        internal float Speed;
        internal ChestState State;
        internal float StillFor;
    }
}
