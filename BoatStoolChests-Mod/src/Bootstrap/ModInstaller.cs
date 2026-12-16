// ModInstaller.cs - the composition root that builds the shared services, the hub page and every feature.

using BepInEx.Configuration;
using BoatStoolChests.Core;
using BoatStoolChests.Features.Example.Infrastructure;
using BoatStoolChests.Features.StoolChests.Infrastructure;
using BoatStoolChests.Presentation.Hub.Registration;
using KydlCore.Common;
using KydlCore.Core;

namespace BoatStoolChests.Bootstrap;

/// <summary>
///     The composition root (spec "Bootstrap"): builds the shared services (<see cref="DependencyRegistry" />), the
///     mod's KY hub page and every feature, and hands the features to the <see cref="FeatureRegistry" /> , which starts
///     / stops each one live by its Enable switch. A new feature = one <c>
///         Add(new XFeature(...))
///     </c>
///     line here.
/// </summary>
internal sealed class ModInstaller
{
    private readonly ConfigFile _config;

    internal ModInstaller(ConfigFile config)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModInstaller.ModInstaller(config={RuleLog.Shown(config)})");
        }

        _config = config;
        Deps = new DependencyRegistry();
        Features = new FeatureRegistry(Deps.Trace);
    }

    /// The running installer (test hooks and Harmony patches ask it which features run). Null before Awake / after
    /// unload.
    internal static ModInstaller Current { get; private set; }

    internal DependencyRegistry Deps { get; }
    internal FeatureRegistry Features { get; }

    /// Expected outcome: true when the hub page is registered and every enabled feature started.
    internal bool Install()
    {
        Current = this;
        bool page = HubTabs.RegisterModPage(_config);
        Add(new ExampleFeature(Deps));
        Add(new StoolChestsFeature());
        bool started = Refresh();
        ModLog.Verbose("ModInstaller: installed " + Features.Count + " feature(s), hub page " + page + ", " +
                       "started " + started);
        return page && started;
    }

    /// Called on every config change. Expected outcome: true when every feature is in the state its switch asks for.
    internal bool Refresh()
    {
        OperationResponse<int> r = Features.Refresh();
        if (r.Status == ResponseStatus.Failed)
        {
            ModLog.Warn("ModInstaller: " + r.Reason);
        }
        else
        {
            ModLog.Verbose("ModInstaller: refresh - " + r);
        }

        return r.IsSuccess;
    }

    /// Mod unload. Expected outcome: true when every feature stopped and the hub page is gone.
    internal bool Uninstall()
    {
        OperationResponse<int> r = Features.StopAll();
        if (!r.IsSuccess)
        {
            ModLog.Warn("ModInstaller: " + r.Reason);
        }

        bool gone = HubTabs.UnregisterModPage();
        if (Current == this)
        {
            Current = null;
        }

        {
            bool uninstalled = r.IsSuccess && gone;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ModInstaller.Uninstall: " +
                               $"returns {RuleLog.Shown(uninstalled)} (line 59)");
            }

            return uninstalled;
        }
    }

    private void Add(IFeature feature)
    {
        OperationResponse<int> r = Features.Add(feature);
        if (!r.IsSuccess)
        {
            ModLog.Error("ModInstaller: feature not added - " + r.Reason);
        }
    }
}
