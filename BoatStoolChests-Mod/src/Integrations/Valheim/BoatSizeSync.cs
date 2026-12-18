// BoatSizeSync.cs - an admin's client tells the server how big the boat chest is, for servers without the size mod.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-041: another mod may enlarge the boat chest on the clients only, and the server sizes the stool chests from
///     the chest it sees. The client of an admin reports the size it sees (one KyRpc message per boat prefab and
///     connection); the server takes it only when the sender is an admin (BoatAdmin.IsAdmin) and the size is believable
///     (BoatSizeRule), keeps it in BepInEx\cache\BoatStoolChests\boat-sizes.csv and uses it for the layout of that
///     prefab. A client that is not an admin sends nothing the server would use; the server logs and ignores it.
/// </summary>
internal static class BoatSizeSync
{
    internal const string Rpc = "BoatStoolChests_BoatSize";
    internal const string FileName = "boat-sizes.csv";

    private static readonly UTF8Encoding Utf8 = new(false);
    private static readonly Dictionary<int, SlotSize> Reported = new();
    private static readonly Dictionary<int, SlotSize> Sent = new();
    private static ZNet _sentTo;

    internal static string FilePath => Path.Combine(JournalFile.FolderPath, FileName);

    /// Registers the message (feature Start) and, on a server, loads the sizes an admin reported earlier.
    internal static bool Register()
    {
        bool ok = KyRpc.Register(Rpc, OnReport);
        if (KyRpc.IsServer)
        {
            Load();
        }

        ModLog.Verbose($"BoatSizeSync.Register: returns {ok}, {Reported.Count} reported sizes");
        return ok;
    }

    /// Server: the boat chest size to use for this prefab, the reported one when an admin reported it, else the
    /// size the server read itself.
    internal static Vector2i Apply(int prefabHash, Vector2i read)
    {
        Vector2i size = read;
        if (Reported.TryGetValue(prefabHash, out SlotSize known) && KyRpc.IsServer)
        {
            size = new Vector2i(known.Width, known.Height);
        }

        ModLog.Every($"BoatSizeSync.Apply.{prefabHash}", 5f,
            $"BoatSizeSync.Apply: prefab {prefabHash}, read {read}, returns {size}");
        return size;
    }

    /// Client: tells the server the boat chest size this client sees; once per prefab, size and connection. The
    /// server's own game and single player never send (they read the chest themselves).
    internal static bool Report(int prefabHash, Vector2i seen)
    {
        if (_sentTo != ZNet.instance)
        {
            Sent.Clear();
            _sentTo = ZNet.instance;
        }

        bool fresh = !KyRpc.IsServer && ZNet.instance != null && seen.x > 0 &&
                     (!Sent.TryGetValue(prefabHash, out SlotSize before) ||
                      before.Width != seen.x || before.Height != seen.y);
        bool sent = false;
        if (fresh)
        {
            var package = new ZPackage();
            package.Write(prefabHash);
            package.Write(seen.x);
            package.Write(seen.y);
            sent = KyRpc.ToServer(Rpc, package);
            if (sent)
            {
                Sent[prefabHash] = new SlotSize(seen.x, seen.y);
            }
        }

        ModLog.Every($"BoatSizeSync.Report.{prefabHash}", 5f,
            $"BoatSizeSync.Report: prefab {prefabHash}, size {seen}, fresh {fresh}, returns {sent}");
        return sent;
    }

    private static void OnReport(long sender, ZPackage package)
    {
        int prefabHash = package.ReadInt();
        int width = package.ReadInt();
        int height = package.ReadInt();
        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefabHash) : null;
        bool boat = prefab != null && BoatIdentity.SupportedBoatNames.Contains(prefab.name);
        string verdict;
        if (!KyRpc.IsServer)
        {
            verdict = "not a server";
        }
        else if (!BoatAdmin.IsAdmin(sender))
        {
            verdict = "refused, the sender is not an admin";
        }
        else if (!boat || !BoatSizeRule.IsPlausible(width, height))
        {
            verdict = "refused, not a boat with stool chests or not a believable size";
        }
        else
        {
            verdict = Take(prefabHash, new SlotSize(width, height)) ? "taken" : "taken before";
        }

        ModLog.Info($"BoatSizeSync.OnReport: sender {sender}, prefab {prefabHash}, size {width}x{height}, {verdict}");
    }

    /// Keeps the size, saves the file and makes the layout read again; false when the server knew it already.
    private static bool Take(int prefabHash, SlotSize size)
    {
        bool changed = !Reported.TryGetValue(prefabHash, out SlotSize known) ||
                       known.Width != size.Width || known.Height != size.Height;
        if (changed)
        {
            Reported[prefabHash] = size;
            Save();
            VanillaChestViews.ResetLayouts();
        }

        ModLog.Verbose($"BoatSizeSync.Take: prefab {prefabHash}, size {size.Width}x{size.Height}, returns {changed}");
        return changed;
    }

    private static void Load()
    {
        Reported.Clear();
        int bad = 0;
        try
        {
            if (File.Exists(FilePath))
            {
                foreach (KeyValuePair<int, SlotSize> pair in
                         BoatSizeRule.Parse(File.ReadAllText(FilePath, Utf8), out bad))
                {
                    Reported[pair.Key] = pair.Value;
                }
            }
        }
        catch (IOException e)
        {
            ModLog.Warn($"BoatSizeSync.Load: cannot read {FilePath}: {e.Message}");
        }

        ModLog.Verbose($"BoatSizeSync.Load: returns {Reported.Count} sizes, {bad} bad lines in {FilePath}");
    }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(JournalFile.FolderPath);
            File.WriteAllText(FilePath, BoatSizeRule.Format(Reported), Utf8);
        }
        catch (IOException e)
        {
            ModLog.Warn($"BoatSizeSync.Save: cannot write {FilePath}: {e.Message}");
        }

        ModLog.Verbose($"BoatSizeSync.Save: {Reported.Count} sizes to {FilePath}");
    }
}
