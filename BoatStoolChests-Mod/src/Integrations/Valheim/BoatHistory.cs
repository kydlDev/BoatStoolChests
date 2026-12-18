// BoatHistory.cs - server: a journal snapshot per world save, so a loaded backup gets its own journal (D-032).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-032. The journal is a file of this PC and does not go back when a world backup is loaded (or after a crash),
///     so chests would look like they lost items. At every world save each boat is stamped and the journal is copied to
///     snapshots\journal-(world)-(stamp).csv; when a boat is first seen after a load, its rows are taken from the
///     snapshot of its stamp. The newest 20 snapshots per world are kept.
/// </summary>
internal static class BoatHistory
{
    private const int Keep = 20;
    private const string Folder = "snapshots";

    private static readonly int SavedHash = "BoatStoolChests_saved".GetStableHashCode();

    private static string FolderPath => Path.Combine(JournalFile.FolderPath, Folder);

    /// The game is about to copy the world for saving: stamp every boat and keep the journal of this moment.
    internal static void OnWorldSave()
    {
        int stamped = 0;
        if (VanillaChestViews.Active && ZNet.instance != null && ZNet.instance.IsServer() && ZDOMan.instance != null)
        {
            string stamp = SnapshotNames.Stamp(DateTime.UtcNow);
            BoatLedger.Poll();
            foreach (ZDO ship in Ships())
            {
                BoatLedger.Track(ship);
                ship.Set(SavedHash, stamp);
                stamped++;
            }

            if (stamped > 0)
            {
                Copy(ZNet.instance.GetWorldUID(), stamp);
            }
        }

        ModLog.Verbose($"BoatHistory.OnWorldSave: returns {stamped} boats stamped");
    }

    /// A boat first seen in this session: its journal rows become the ones of the world save it came from.
    internal static bool Restore(ZDO ship)
    {
        bool restored = false;
        string stamp = ship.GetString(SavedHash, string.Empty);
        string boatId = ship.GetString(BoatIdentity.BoatIdHash, string.Empty);
        if (stamp.Length > 0 && ChestKey.IsValidBoatId(boatId) && ZNet.instance != null)
        {
            string path = Path.Combine(FolderPath, SnapshotNames.FileName(ZNet.instance.GetWorldUID(), stamp));
            List<JournalChest> saved = File.Exists(path)
                ? JournalFile.Load(path).Where(c => IsOf(c, boatId)).ToList()
                : new List<JournalChest>();
            if (saved.Count > 0)
            {
                var rows = JournalFile.Load().Where(c => !IsOf(c, boatId)).Concat(saved).ToList();
                restored = JournalFile.Save(rows);
                BoatLedger.ConfirmShown(ship);
            }
            else
            {
                // no snapshot (pruned, another PC): the boat's content is all that is known, never a false loss
                restored = BoatLedger.Confirm(ship, null);
            }

            ModLog.State("journal of a loaded boat", "current", "world save",
                $"boat {boatId}, stamp {stamp}, {saved.Count} rows from the snapshot");
        }

        ModLog.Verbose($"BoatHistory.Restore: ship {ship.m_uid}, stamp {stamp}, returns {restored}");
        return restored;
    }

    private static bool IsOf(JournalChest chest, string boatId)
    {
        bool of = ChestKey.TryParse(chest.Key, out string id, out _) && id == boatId;
        ModLog.Verbose($"BoatHistory.IsOf: {chest.Key}, boat {boatId}, returns {of}");
        return of;
    }

    internal static List<ZDO> Ships()
    {
        var ships = new List<ZDO>();
        foreach (string name in BoatIdentity.SupportedBoatNames)
        {
            int sector = 0;
            while (!ZDOMan.instance.GetAllZDOsWithPrefabIterative(name, ships, ref sector))
            {
                ModLog.Verbose($"BoatHistory.Ships: {name}, sector {sector}");
            }
        }

        var boats = ships.Where(s => VanillaChestViews.LayoutOf(s) != null).ToList();
        ModLog.Verbose($"BoatHistory.Ships: returns {boats.Count} boats");
        return boats;
    }

    private static void Copy(long world, string stamp)
    {
        try
        {
            if (File.Exists(JournalFile.FilePath))
            {
                Directory.CreateDirectory(FolderPath);
                File.Copy(JournalFile.FilePath, Path.Combine(FolderPath, SnapshotNames.FileName(world, stamp)), true);
                IEnumerable<string> names = Directory.GetFiles(FolderPath).Select(Path.GetFileName);
                foreach (string old in SnapshotNames.Expired(names, world, Keep))
                {
                    File.Delete(Path.Combine(FolderPath, old));
                }
            }

            ModLog.Verbose($"BoatHistory.Copy: world {world}, stamp {stamp}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ModLog.Warn($"BoatHistory.Copy: {e.GetType().FullName}: cannot write the snapshot {stamp} in " +
                        $"{FolderPath}: {e.Message}");
        }
    }
}
