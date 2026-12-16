// ChestSizePatch.cs - Harmony prefix that gives a stool chest its saved size before the game builds its inventory.

using BoatStoolChests.Integrations.Valheim;
using HarmonyLib;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Harmony;

/// <summary>
///     A stool chest keeps its width and height in its ZDO (D-016). Container.Awake builds the inventory from the
///     prefab's m_width / m_height, so this prefix sets them first. Every client with the mod does the same, so the
///     chest has the same size for all of them. Chests without the saved size (every other container) are not touched.
/// </summary>
[HarmonyPatch(typeof(Container), "Awake")]
internal static class ChestSizePatch
{
    [HarmonyPrefix]
    private static void Prefix(Container __instance)
    {
        ZNetView view = __instance.GetComponent<ZNetView>();
        ZDO zdo = view != null && view.GetZDO() != null ? view.GetZDO() : null;
        if (zdo != null && StoolChestSize.TryRead(zdo, out int width, out int height))
        {
            ModLog.Verbose($"ChestSizePatch.Prefix: chest {__instance.name} gets {width}x{height}");
            __instance.m_width = width;
            __instance.m_height = height;
        }
    }
}
