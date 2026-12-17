// AzuBoxes.cs - the two AzuCraftyBoxes API calls, found by reflection: no build dependency on that mod.

using System;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>AzuCraftyBoxes.API.AddContainer / RemoveContainer, when that mod is installed.</summary>
internal static class AzuBoxes
{
    internal const string Guid = "Azumatt.AzuCraftyBoxes";

    private static MethodInfo _add;
    private static MethodInfo _remove;
    private static bool _looked;

    /// The mod is loaded and offers both calls.
    internal static bool Present
    {
        get
        {
            Find();
            bool present = _add != null && _remove != null;
            ModLog.Every("AzuBoxes.Present", 30d, $"AzuBoxes.Present: returns {present}");
            return present;
        }
    }

    internal static void Add(Container container)
    {
        Call(_add, container);
        ModLog.Verbose($"AzuBoxes.Add: {container.name}");
    }

    internal static void Remove(Container container)
    {
        Call(_remove, container);
        ModLog.Verbose($"AzuBoxes.Remove: {container.name}");
    }

    private static void Find()
    {
        if (!_looked && Chainloader.PluginInfos.ContainsKey(Guid))
        {
            _looked = true;
            Type api = AccessTools.TypeByName("AzuCraftyBoxes.API");
            _add = api != null ? AccessTools.Method(api, "AddContainer", new[] { typeof(Container) }) : null;
            _remove = api != null ? AccessTools.Method(api, "RemoveContainer", new[] { typeof(Container) }) : null;
            ModLog.Verbose($"AzuBoxes.Find: api {api != null}, add {_add != null}, remove {_remove != null}");
        }
    }

    private static void Call(MethodInfo method, Container container)
    {
        try
        {
            method?.Invoke(null, new object[] { container });
            ModLog.Verbose($"AzuBoxes.Call: {method?.Name}, container {container.name}");
        }
        catch (TargetInvocationException e)
        {
            ModLog.Warn($"AzuBoxes.Call: {e.GetType().FullName}: {e.Message}; {method?.Name} failed with " +
                        $"{e.InnerException?.GetType().FullName}: {e.InnerException?.Message}");
        }
    }
}
