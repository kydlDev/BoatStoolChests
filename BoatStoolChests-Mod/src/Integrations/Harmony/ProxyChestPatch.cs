// ProxyChestPatch.cs - nobody opens a stool chest proxy by hand: it is only there for crafting and storing mods.

using BoatStoolChests.Integrations.Valheim;
using HarmonyLib;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Harmony;

/// <summary>D-035: opening a proxy as a chest would bypass the server's chest lock.</summary>
[HarmonyPatch(typeof(Container), nameof(Container.Interact))]
internal static class ProxyChestInteractPatch
{
    [HarmonyPrefix]
    private static bool Prefix(Container __instance, ref bool __result)
    {
        bool run = !CraftProxy.Proxies.Contains(__instance);
        if (!run)
        {
            __result = false;
        }

        ModLog.Verbose($"ProxyChestInteractPatch.Prefix: {__instance.name}, returns run={run}");
        return run;
    }
}
