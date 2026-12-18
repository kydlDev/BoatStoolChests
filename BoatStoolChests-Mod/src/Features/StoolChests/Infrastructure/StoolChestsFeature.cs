// StoolChestsFeature.cs - the stool chests feature: its gate; the chests themselves are added in later steps.

using BoatStoolChests.Configuration;
using BoatStoolChests.Core;
using BoatStoolChests.Integrations.Valheim;
using BoatStoolChests.Presentation.Hub.Registration;
using KydlCore.Common;
using KydlCore.Core;
using UnityEngine;

namespace BoatStoolChests.Features.StoolChests.Infrastructure;

/// <summary>
///     Adapter of the stool chests feature (decisions D-004, D-006, D-015). It owns the game-side state of the feature
///     and starts / stops everything it contributes. Gate: Enable Mod only.
/// </summary>
internal sealed class StoolChestsFeature : IFeature
{
    internal const string FeatureId = "stoolchests";

    private GameObject _host;
    private bool _running;

    public string Id => FeatureId;

    public bool IsEnabled()
    {
        bool enabled = ModSettings.FeatureOn(null);
        if (ModLog.IsDue("StoolChestsFeature.IsEnabled", RuleLog.DetailSeconds))
        {
            ModLog.Every("StoolChestsFeature.IsEnabled", RuleLog.DetailSeconds,
                $"StoolChestsFeature.IsEnabled: returns {enabled}");
        }

        return enabled;
    }

    public bool Start()
    {
        ModLog.State("stool chests feature", "stopped", "started", "boat chest views on the server (D-022)");
        VanillaChestViews.Active = true;
        _host = new GameObject("BoatStoolChests.SeatWatcher");
        Object.DontDestroyOnLoad(_host);
        _host.AddComponent<SeatWatcher>();
        CraftChestServer.Register();
        _host.AddComponent<CraftChestProxies>();
        _host.AddComponent<StoolKeyWatcher>();
        _host.AddComponent<BoatSizeWatcher>();
        BoatAdmin.Register();
        BoatSizeSync.Register();
        StoolWindowServer.Register();
        StoolWindowClient.Register();
        HubTabs.AddChestsTab();
        _running = true;
        ModLog.Verbose($"StoolChestsFeature.Start: returns running={_running}");
        return _running;
    }

    public bool Stop()
    {
        ModLog.State("stool chests feature", "started", "stopped", "boat chest views off, stored items stay");
        VanillaChestViews.Active = false;
        VanillaChestViews.ClearForced();
        HubTabs.RemoveChestsTab();
        Object.Destroy(_host);
        _host = null;
        _running = false;
        ModLog.Verbose($"StoolChestsFeature.Stop: returns running={_running}");
        return !_running;
    }
}
