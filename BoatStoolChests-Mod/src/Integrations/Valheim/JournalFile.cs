// JournalFile.cs - the journal file in BepInEx\cache: atomic writes with a .bak copy; the mod never deletes it.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     Reads and writes the chest journal (decision D-009): BepInEx\cache\BoatStoolChests\journal.csv. A save writes a
///     new file next to it, keeps the previous one as journal.bak and then swaps them, so a crash in the middle leaves
///     a complete file. The mod never deletes the journal or its backup.
/// </summary>
internal static class JournalFile
{
    internal const string FolderName = "BoatStoolChests";
    internal const string FileName = "journal.csv";

    private static readonly UTF8Encoding Utf8 = new(false);

    internal static string FolderPath => ModCache.Dir(FolderName);

    internal static string FilePath => Path.Combine(FolderPath, FileName);

    /// The chests in the journal; an empty list when there is no journal yet (a warning says so, so a deleted file does
    /// not go unnoticed) or when it cannot be read (the file is left untouched).
    internal static List<JournalChest> Load()
    {
        List<JournalChest> current = Load(FilePath);
        ModLog.Verbose($"JournalFile.Load: current journal, returns {current.Count} chests");
        return current;
    }

    /// The chests of one journal file (the journal itself or a snapshot of it).
    internal static List<JournalChest> Load(string path)
    {
        var chests = new List<JournalChest>();
        if (!File.Exists(path))
        {
            ModLog.Warn(
                $"JournalFile.Load: no journal at {path} - fine for a new world; if chests are missing, restore " +
                "the file (or journal.bak) there before starting the world");
        }
        else
        {
            try
            {
                chests = JournalFormat.Parse(File.ReadAllText(path, Utf8), out int bad);
                if (bad > 0)
                {
                    ModLog.Warn($"JournalFile.Load: {bad} chest line(s) in {path} could not be read and were skipped");
                }
            }
            catch (IOException e)
            {
                ModLog.Warn($"JournalFile.Load: cannot read {path}: {e.Message}");
            }
        }

        ModLog.Verbose($"JournalFile.Load: returns {chests.Count} chests");
        return chests;
    }

    /// Writes the journal; true when the new file is in place.
    internal static bool Save(IReadOnlyList<JournalChest> chests)
    {
        bool saved = false;
        string path = FilePath;
        string temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(FolderPath);
            File.WriteAllText(temp, JournalFormat.Serialize(chests), Utf8);
            if (File.Exists(path))
            {
                File.Replace(temp, path, Path.ChangeExtension(path, ".bak"));
            }
            else
            {
                File.Move(temp, path);
            }

            saved = true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ModLog.Warn($"JournalFile.Save: cannot write {path}: {e.Message}");
        }

        ModLog.Verbose($"JournalFile.Save: {chests.Count} chests, returns {saved}");
        return saved;
    }
}
