// WorldSavePatch.cs - Harmony prefix on the game's world save: the boats are stamped before they are copied.

using BoatStoolChests.Integrations.Valheim;
using HarmonyLib;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Harmony;

/// <summary>
///     D-032: ZDOMan.PrepareSave copies the world on the main thread; the journal snapshot belongs to it.
/// </summary>
[HarmonyPatch(typeof(ZDOMan), nameof(ZDOMan.PrepareSave))]
internal static class WorldSavePatch
{
    [HarmonyPrefix]
    private static void Prefix()
    {
        BoatHistory.OnWorldSave();
        ModLog.Verbose(
            $"WorldSavePatch.Prefix: world save prepared, server {ZNet.instance != null && ZNet.instance.IsServer()}");
    }
}
