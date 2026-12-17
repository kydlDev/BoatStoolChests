// CraftTestHooks.cs - DrakesTestLab hooks for crafting mods: fill a chest, count items, craft from what is found.

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Crafts with the two calls the game's Craft button uses (HaveRequirements, ConsumeResources), which crafting mods
///     such as AzuCraftyBoxes patch, and counts where the material came from.
/// </summary>
internal static class CraftTestHooks
{
    /// Replaces the chest of the slot with one stack and records it: "put 20 Wood".
    [TestHook("BoatStoolChests.craft.put")]
    private static string Put(GameObject ship, int slot, string prefab, int count)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        GameObject item = ObjectDB.instance.GetItemPrefab(prefab);
        string result = "FAIL: no ship or item";
        if (zdo != null && item != null)
        {
            var inventory = new Inventory("BoatStoolChests.craft", null, 5, 2);
            inventory.AddItem(item, count);
            var package = new ZPackage();
            inventory.Save(package);
            bool shown = slot == zdo.GetInt(BoatSlots.ShownHash);
            zdo.SetOwner(ZDOMan.GetSessionID());
            zdo.Set(shown ? ZDOVars.s_items : BoatSlots.SlotHash(slot), package.GetArray());
            if (shown)
            {
                BoatLedger.ConfirmShown(zdo);
            }
            else
            {
                BoatLedger.Confirm(zdo, new[] { slot });
            }

            result = $"put {count} {prefab}";
        }

        ModLog.Verbose($"CraftTestHooks.Put: slot {slot}, returns {result}");
        return result;
    }

    /// Where the item is now: "chest0 14, chest1 30, chest2 0, pockets 0, total 44".
    [TestHook("BoatStoolChests.craft.count")]
    private static string Count(GameObject ship, string prefab)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        ShipLayout layout = zdo != null ? VanillaChestViews.LayoutOf(zdo) : null;
        string result = "FAIL: no ship";
        if (layout != null && Player.m_localPlayer != null)
        {
            int shown = zdo.GetInt(BoatSlots.ShownHash);
            var chests = Enumerable.Range(0, layout.Sizes.Count)
                .Select(s => Of(BoatSlots.Read(zdo.GetByteArray(s == shown ? ZDOVars.s_items : BoatSlots.SlotHash(s))),
                    prefab))
                .ToList();
            int pockets = Of(Player.m_localPlayer.GetInventory().GetAllItems(), prefab);
            result = string.Join(", ", chests.Take(3).Select((n, s) => $"chest{s} {n}")) +
                     $", pockets {pockets}, total {chests.Sum() + pockets}";
        }

        ModLog.Verbose($"CraftTestHooks.Count: {prefab}, returns {result}");
        return result;
    }

    /// Crafts one of the item when the game (with its mods) says it can: "crafted Club" or "cannot craft Club".
    [TestHook("BoatStoolChests.craft.make")]
    private static string Make(string prefab)
    {
        Recipe recipe = ObjectDB.instance.m_recipes.FirstOrDefault(r => r.m_item != null && r.m_item.name == prefab);
        Player player = Player.m_localPlayer;
        string result = "FAIL: no recipe or player";
        if (recipe != null && player != null)
        {
            result = $"cannot craft {prefab}";
            if (player.HaveRequirements(recipe, false, 1))
            {
                player.ConsumeResources(recipe.m_resources, 1);
                result = $"crafted {prefab}";
            }
        }

        ModLog.Verbose($"CraftTestHooks.Make: returns {result}");
        return result;
    }

    private static int Of(IEnumerable<ItemDrop.ItemData> items, string prefab)
    {
        int count = items.Where(i => i.m_dropPrefab != null && i.m_dropPrefab.name == prefab).Sum(i => i.m_stack);
        ModLog.Verbose($"CraftTestHooks.Of: {prefab}, returns {count}");
        return count;
    }
}
