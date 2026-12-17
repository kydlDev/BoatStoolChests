// SizeTestHooks.cs - DrakesTestLab hooks for boat chests another mod made bigger: sizes, and a stack in a far cell.

using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>Reports what size the mod sees and puts a stack into the last cell of the live boat chest.</summary>
internal static class SizeTestHooks
{
    /// "boat 8x30, stool 8x30, live 8x30": the server's layout and the chest the game built.
    [TestHook("BoatStoolChests.size.report")]
    private static string Report(GameObject ship)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        ShipLayout layout = zdo != null ? VanillaChestViews.LayoutOf(zdo) : null;
        Container live = ship != null ? ship.GetComponentInChildren<Container>(true) : null;
        string result = layout != null && live != null
            ? $"boat {layout.Sizes[0].Width}x{layout.Sizes[0].Height}, stool {layout.Sizes[1].Width}x" +
              $"{layout.Sizes[1].Height}, live {live.m_width}x{live.m_height}"
            : "FAIL: no ship";
        ModLog.Verbose($"SizeTestHooks.Report: returns {result}");
        return result;
    }

    /// Puts a stack into the bottom right cell of the live boat chest, as a player would: "put at 14,7".
    [TestHook("BoatStoolChests.size.putLast")]
    private static string PutLast(GameObject ship, string prefab, int count)
    {
        Container live = ship != null ? ship.GetComponentInChildren<Container>(true) : null;
        GameObject item = ObjectDB.instance.GetItemPrefab(prefab);
        string result = "FAIL: no chest or item";
        if (live != null && item != null)
        {
            ItemDrop.ItemData data = item.GetComponent<ItemDrop>().m_itemData.Clone();
            data.m_dropPrefab = item;
            data.m_stack = count;
            data.m_gridPos = new Vector2i(live.m_width - 1, live.m_height - 1);
            Inventory inventory = live.GetInventory();
            live.GetComponentInParent<ZNetView>().ClaimOwnership();
            inventory.GetAllItems().Add(data);
            inventory.m_onChanged?.Invoke();
            result = $"put at {data.m_gridPos.x},{data.m_gridPos.y}";
        }

        ModLog.Verbose($"SizeTestHooks.PutLast: {prefab} x{count}, returns {result}");
        return result;
    }
}
