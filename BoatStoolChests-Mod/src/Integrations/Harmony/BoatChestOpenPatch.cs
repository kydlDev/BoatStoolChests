// BoatChestOpenPatch.cs - Harmony prefixes on the server's RPC routing: boat chest open requests go to
// VanillaChestViews.

using BoatStoolChests.Core;
using BoatStoolChests.Integrations.Valheim;
using HarmonyLib;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Harmony;

/// <summary>
///     Idea S1 (D-022): every routed RPC passes the server, either handled there (the server owns the target) or
///     forwarded to the owner. Both paths are patched, so the server sees each boat chest open request once, whoever
///     owns the ship. A request the server answered itself is not handled or forwarded by the game. Runs for every
///     routed RPC, so the status line is throttled.
/// </summary>
[HarmonyPatch(typeof(ZRoutedRpc), "HandleRoutedRPC")]
internal static class BoatChestOpenHandlePatch
{
    [HarmonyPrefix]
    private static bool Prefix(ZRoutedRpc.RoutedRPCData data)
    {
        bool run = !VanillaChestViews.Intercept(data);
        if (ModLog.IsDue("BoatChestOpenHandlePatch.Prefix", RuleLog.DetailSeconds))
        {
            ModLog.Every("BoatChestOpenHandlePatch.Prefix", RuleLog.DetailSeconds,
                $"BoatChestOpenHandlePatch.Prefix: method {data.m_methodHash}, returns run={run}");
        }

        return run;
    }
}

/// <summary>The forwarding half of <see cref="BoatChestOpenHandlePatch" />.</summary>
[HarmonyPatch(typeof(ZRoutedRpc), "RouteRPC")]
internal static class BoatChestOpenRoutePatch
{
    [HarmonyPrefix]
    private static bool Prefix(ZRoutedRpc.RoutedRPCData rpcData)
    {
        bool run = !VanillaChestViews.Intercept(rpcData);
        if (ModLog.IsDue("BoatChestOpenRoutePatch.Prefix", RuleLog.DetailSeconds))
        {
            ModLog.Every("BoatChestOpenRoutePatch.Prefix", RuleLog.DetailSeconds,
                $"BoatChestOpenRoutePatch.Prefix: method {rpcData.m_methodHash}, returns run={run}");
        }

        return run;
    }
}
