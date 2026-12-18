// DepositOrderPatch.cs - Harmony patch on Inventory: the free cell the game picks in a stool chest window.
// kydl:read-only-observer - the patch only chooses the search direction for a cell; it never drives a creature.

using BoatStoolChests.Configuration;
using BoatStoolChests.Core;
using BoatStoolChests.Integrations.Valheim;
using HarmonyLib;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Harmony;

/// <summary>
///     Inventory.AddItem asks FindEmptySlot(topFirst) for a cell, and the game answers "from the bottom" for most
///     items. In the window of a stool chest or the mast overview the player picks the direction ([General] Deposit
///     Order). Every other inventory is left alone.
/// </summary>
[HarmonyPatch(typeof(Inventory), "FindEmptySlot")]
internal static class DepositOrderPatch
{
    [HarmonyPrefix]
    private static void Prefix(Inventory __instance, ref bool topFirst)
    {
        DepositOrder order = ModSettings.DepositOrder != null
            ? DepositOrders.Parse(ModSettings.DepositOrder.Value)
            : DepositOrder.Game;
        bool ours = order != DepositOrder.Game && LocalChestWindow.Chest != null &&
                    LocalChestWindow.Chest.GetInventory() == __instance;
        if (ours)
        {
            topFirst = order == DepositOrder.FromTop;
        }

        if (ours)
        {
            ModLog.Every("DepositOrderPatch.Prefix", 2d, $"DepositOrderPatch.Prefix: {order}, topFirst {topFirst}");
        }
    }
}
