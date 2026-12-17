// ChestOpenTracePatch.cs - debug-only trace of who opens the game's chest window and what a chest answers.

using System;
using BoatStoolChests.Core;
using BoatStoolChests.Integrations.Valheim;
using HarmonyLib;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Harmony;

/// <summary>Names the caller of every chest window while Debug log is on (window-lock lab failure, T-027).</summary>
[HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
internal static class InventoryShowTracePatch
{
    [HarmonyPostfix]
    private static void Postfix(Container container)
    {
        if (RuleLog.DebugOn != null && RuleLog.DebugOn())
        {
            string name = container != null ? container.name : "<none>";
            bool own = container != null && ReferenceEquals(container, LocalChestWindow.Chest);
            ModLog.Verbose($"InventoryShowTracePatch.Postfix: container={name}, modWindow={own}, " +
                           $"caller={Environment.StackTrace}");
        }
    }
}

/// <summary>The chest's answer to an open request, with its sender, while Debug log is on.</summary>
[HarmonyPatch(typeof(Container), "RPC_OpenResponse")]
internal static class ContainerOpenResponseTracePatch
{
    [HarmonyPrefix]
    private static void Prefix(Container __instance, long uid, bool granted)
    {
        if (RuleLog.DebugOn != null && RuleLog.DebugOn())
        {
            ModLog.Verbose($"ContainerOpenResponseTracePatch.Prefix: chest={__instance.name}, sender={uid}, " +
                           $"granted={granted}");
        }
    }
}
