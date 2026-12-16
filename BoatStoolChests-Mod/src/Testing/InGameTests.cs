// InGameTests.cs - the in-game tests Kydl.GameProbe runs at the main menu and in a world.

using BepInEx.Bootstrap;
using BoatStoolChests.Bootstrap;
using BoatStoolChests.Configuration;
using KydlCore.Common;
using KydlCore.Core;

namespace BoatStoolChests.Testing;

/// <summary>
///     In-game tests run by the user's Kydl.GameProbe (dev tool, never a dependency: it finds this class by its NAME
///     `InGameTests`). Startup_* run when the main menu is reached; World_* run 5 s after a world is loaded; both again
///     on GameProbe's RetestKey (PageDown). Each method: static, no parameters, returns a text starting with PASS /
///     FAIL / SKIP and the detail with numbers
///     + units, e.g. "FAIL: coil radius 0.900 m, expected 0.180 m". null or an exception counts as FAIL. Results land
///     in the session report. Keep them cheap and read-only: they also run in players' games when GameProbe is
///     installed there (it never is for players).
/// </summary>
internal static class InGameTests
{
    private const string CoreGuid = "com.kydldev.KydlCore";

    /// The player config is bound and the mod is switched on.
    internal static string Startup_ConfigBound()
    {
        if (ModSettings.EnableMod == null)
        {
            return "FAIL: ModSettings.Bind did not run (EnableMod is null)";
        }

        return ModSettings.On ? "PASS: EnableMod on" : "SKIP: EnableMod is off in the config";
    }

    /// The installer ran and the feature registry holds the mod's features (each started per its Enable switch).
    internal static string Startup_FeaturesInstalled()
    {
        ModInstaller inst = ModInstaller.Current;
        if (inst == null)
        {
            return "FAIL: ModInstaller.Install did not run";
        }

        int running = 0;
        foreach (IFeature f in inst.Features.All)
        {
            if (inst.Features.IsRunning(f.Id))
            {
                running++;
            }
        }

        ModLog.Verbose("InGameTests: Startup_FeaturesInstalled " + inst.Features.Count + " feature(s)," +
                       " " + running + " running");
        return inst.Features.Count > 0
            ? "PASS: " + inst.Features.Count + " feature(s), " + running + " runnin" +
              "g"
            : "FAIL: no feature registered";
    }

    /// KydlCore (hard dependency, T-070) is loaded: it owns the KY hub (F6) with this mod's tabs.
    internal static string Startup_CoreLoaded()
    {
        bool loaded = Chainloader.PluginInfos.ContainsKey(CoreGuid);
        ModLog.Verbose("InGameTests: Startup_CoreLoaded " + loaded);
        return loaded
            ? "PASS: " + CoreGuid + " is loaded"
            : "FAIL:" +
              " " + CoreGuid + " is not loaded (this mod requires it)";
    }

    /// The local player exists once a world is loaded (example of a World_ test; replace with the mod's own checks).
    internal static string World_PlayerPresent()
    {
        Player p = Player.m_localPlayer;
        ModLog.Verbose("InGameTests: World_PlayerPresent player " + (p != null ? p.GetPlayerName() : "null"));
        return p != null
            ? "PASS: " + p.GetPlayerName() + " at " + p.transform.position.ToString("F1")
            : "FAIL: " +
              "no local player 5 s after the world loaded";
    }
}
