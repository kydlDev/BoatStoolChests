// Plugin.cs - the BepInEx entry point of BoatStoolChests (log, config, texts, features, Harmony).

using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BoatStoolChests.Bootstrap;
using BoatStoolChests.Configuration;
using BoatStoolChests.Core;
using BoatStoolChests.Ui;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

// the assembly carries the mod version (Sonar S3904); a test keeps ModVersion = manifest.json
[assembly: AssemblyVersion(Plugin.ModVersion)]

namespace BoatStoolChests.Bootstrap;

/// <summary>
///     BoatStoolChests: TBD - ask the user and update this line. Entry point. Order in Awake matters: log first, then
///     the config (player settings), then text, then everything that uses them.
/// </summary>
[BepInPlugin(ModGuid, ModName, ModVersion)]
// HARD dependency on KydlCore (T-070): BepInEx loads KydlCore first and refuses to load this mod without it (or with an
// older one). The version here = the KydlCore version in manifest.json (a test checks it). Raise both together when the
// mod needs a newer KydlCore.
[BepInDependency("com.kydldev.KydlCore", "1.3.0")]
// optional: loaded first when present, so the stool chest crafting setting can be offered (D-033)
[BepInDependency("Azumatt.AzuCraftyBoxes", BepInDependency.DependencyFlags.SoftDependency)]
// Network compatibility (exact version on every player) comes from KydlCore's ServerSync, see ModSync.cs.
public sealed class Plugin : BaseUnityPlugin, IDisposable
{
    // ModGuid never changes after the first release. ModVersion = manifest.json version_number = newest CHANGELOG
    // heading (tests check it).
    internal const string ModGuid = "com.kydldev.BoatStoolChests";
    internal const string ModName = "BoatStoolChests";
    internal const string ModVersion = "1.0.0";
    internal const string BundleName = "boatstoolchests";

    private ConfigReloader _cfgWatcher;
    private ModInstaller _installer;

    internal static Plugin Instance { get; private set; }

    /// This mod's AssetBundle (null while the mod has none yet: Unity has not built one).
    internal static AssetBundle Bundle { get; private set; }

    private void Awake()
    {
        Instance = this;
        ModLog.Init(Logger, ModName, () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value);
        RuleLog.Sink = ModLog.Verbose; // the pure code logs through ModLog (PROJECT_RULES 8)
        RuleLog.DebugOn = () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value;
        ModLog.Info(ModName + " " + ModVersion + " loaded (dll built " +
                    File.GetLastWriteTime(typeof(Plugin).Assembly.Location).ToString("yyyy-MM-dd HH:mm:ss") +
                    ")");

        // the UI kit, its log, the input lock and the F6 hub belong to KydlCore: this mod sets no log sink / owner /
        // lock and has no menu key
        ModSettings.Bind(Config);
        // section names, setting names, descriptions and drop-down values go into the translation table, so the F6
        // page shows them in the player's language (the .cfg file stays English)
        KyConfigText.Register(Config);
        // KydlCore ServerSync: the version check and (with ModSync.Share(entry)) server-synced settings
        ModSync.Start();
        _cfgWatcher = new ConfigReloader(Config);
        Loc.Register(UiText.En); // Ui. = BoatStoolChests.Ui (the Unity project's views and texts, linked into the mod)

        Bundle = LoadBundle();
        // Harmony patches live in src/Integrations/Harmony; each one asks the FeatureRegistry whether its feature runs
        new Harmony(ModGuid).PatchAll(typeof(Plugin).Assembly);
        _installer = new ModInstaller(Config);
        bool installed =
            _installer.Install(); // features + the mod's KY hub page (F6), started per their Enable switches
        Config.SettingChanged +=
            OnSettingChanged; // a player's config change switches features at once (PROJECT_RULES 17)
        ModLog.Verbose("Plugin: Awake finished (architecture " + Architecture.Tag +
                       ", Harmony patches applied, installer " + (installed ? "ok" : "had failures") + ")");
    }

    /// Every plugin is loaded and has patched: settings that depend on other mods are bound now.
    private void Start()
    {
        bool offered = ModSettings.BindStoolCrafting(Config);
        KyConfigText.Register(Config); // a later Bind: the tables merge, the new setting gets its translatable text
        ModLog.Verbose($"Plugin.Start: stool chest crafting offered {offered}");
    }

    private void Update()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Plugin.Update", RuleLog.StatusSeconds,
                $"Plugin.Update: tick - installer={(_installer != null ? "installed" : "<none>")}, " +
                $"configWatcher={(_cfgWatcher != null ? "watching" : "<none>")}");
        }

        if (_cfgWatcher != null)
        {
            _cfgWatcher.Tick();
        }
    }

    private void OnDestroy()
    {
        bool hadInstaller = _installer != null, hadWatcher = _cfgWatcher != null;
        Config.SettingChanged -= OnSettingChanged;
        if (_installer != null)
        {
            _installer.Uninstall();
            _installer = null;
        }

        Dispose();
        ModLog.Verbose(
            $"Plugin: destroyed - config listener removed, " +
            $"installer {(hadInstaller ? "uninstalled" : "was never installed")}, config " +
            $"watcher {(hadWatcher ? "disposed" : "was never created")}");
    }

    /// <summary>Stops the config file watcher (called from OnDestroy; safe to call twice).</summary>
    public void Dispose()
    {
        bool hadWatcher = _cfgWatcher != null;
        if (_cfgWatcher != null)
        {
            _cfgWatcher.Dispose();
            _cfgWatcher = null;
        }

        ModLog.Verbose("Plugin.Dispose: config watcher " + (hadWatcher ? "disposed" : "was already gone"));
    }

    private void OnSettingChanged(object sender, SettingChangedEventArgs e)
    {
        ModLog.Verbose("Plugin: config [" + e.ChangedSetting.Definition.Section + "] " +
                       e.ChangedSetting.Definition.Key + " changed - refreshing the features");
        if (_installer != null)
        {
            _installer.Refresh();
        }
    }

    // 1) embedded in the DLL (Kydl.Mod.targets embeds Assets\<bundle>; read fully into memory: LoadFromStream breaks
    // once the stream
    //    is disposed), 2) the file next to the DLL (the Gale test profile gets both). No bundle at all is normal for a
    //    new mod.
    private static AssetBundle LoadBundle()
    {
        Assembly asm = typeof(Plugin).Assembly;
        foreach (string res in asm.GetManifestResourceNames())
        {
            if (res != BundleName && !res.EndsWith("." + BundleName))
            {
                continue;
            }

            using (Stream stream = asm.GetManifestResourceStream(res))
            {
                using (var ms = new MemoryStream())
                {
                    if (stream != null)
                    {
                        stream.CopyTo(ms);
                    }

                    var b = AssetBundle.LoadFromMemory(ms.ToArray());
                    if (b != null)
                    {
                        ModLog.Verbose("Plugin: bundle '" + BundleName + "' loaded from the DLL (" +
                                       b.GetAllAssetNames().Length + " asset(s))");
                        return b;
                    }

                    ModLog.Warn("Plugin: the embedded bundle '" + res + "' could not be loaded");
                }
            }
        }

        string path = Path.Combine(Path.GetDirectoryName(asm.Location) ?? "", BundleName);
        if (!File.Exists(path))
        {
            ModLog.Verbose("Plugin: no bundle '" + BundleName + "' (not embedded, not at " + path +
                           ") - fine until the mod has assets");
            return null;
        }

        var fromFile = AssetBundle.LoadFromFile(path);
        if (fromFile == null)
        {
            ModLog.Warn("Plugin: bundle file " + path + " could not be loaded");
        }
        else
        {
            ModLog.Verbose("Plugin: bundle loaded from " + path);
        }

        return fromFile;
    }
}
