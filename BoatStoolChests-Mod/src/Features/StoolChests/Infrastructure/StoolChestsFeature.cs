// StoolChestsFeature.cs - the stool chests feature: its gate; the chests themselves are added in later steps.

using BoatStoolChests.Configuration;
using BoatStoolChests.Core;
using KydlCore.Common;
using KydlCore.Core;

namespace BoatStoolChests.Features.StoolChests.Infrastructure;

/// <summary>
///     Adapter of the stool chests feature (decisions D-004, D-006, D-015). It owns the game-side state of the feature
///     and starts / stops everything it contributes. Gate: Enable Mod only.
/// </summary>
internal sealed class StoolChestsFeature : IFeature
{
    internal const string FeatureId = "stoolchests";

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
        ModLog.State("stool chests feature", "stopped", "started", "no chests are created yet (T-008)");
        _running = true;
        ModLog.Verbose($"StoolChestsFeature.Start: returns running={_running}");
        return _running;
    }

    public bool Stop()
    {
        ModLog.State("stool chests feature", "started", "stopped", "nothing to remove yet");
        _running = false;
        ModLog.Verbose($"StoolChestsFeature.Stop: returns running={_running}");
        return !_running;
    }
}
