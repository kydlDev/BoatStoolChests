// TidyTestHooks.cs - DrakesTestLab hooks for tidy-on-close (D-010): split stacks in a chest, read its cells.

using System.Linq;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>Seeds a chest of a boat with untidy stacks and reports where its stacks sit.</summary>
internal static class TidyTestHooks
{
    /// Writes Stone 3 at (0,1), Wood 20 at (2,1) and Wood 30 at (4,1) into the chest of the slot: "seeded".
    [TestHook("BoatStoolChests.tidy.seed")]
    private static string Seed(GameObject ship, int slot)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        string result = "FAIL: no ship";
        if (zdo != null)
        {
            var inventory = new Inventory("BoatStoolChests.tidy", null, 5, 2);
            bool stone = Put(inventory, "Stone", 3, 0);
            bool first = Put(inventory, "Wood", 20, 2);
            bool second = Put(inventory, "Wood", 30, 4);
            bool added = stone && first && second;
            var package = new ZPackage();
            inventory.Save(package);
            zdo.SetOwner(ZDOMan.GetSessionID());
            zdo.Set(Key(zdo, slot), package.GetArray());
            if (slot == zdo.GetInt(BoatSlots.ShownHash))
            {
                BoatLedger.ConfirmShown(zdo);
            }
            else
            {
                BoatLedger.Confirm(zdo, new[] { slot });
            }

            result = added ? "seeded" : "FAIL: not added";
        }

        ModLog.Verbose($"TidyTestHooks.Seed: slot {slot}, returns {result}");
        return result;
    }

    /// The stacks of the chest in reading order: "Stone 3@0,0 Wood 50@1,0".
    [TestHook("BoatStoolChests.tidy.cells")]
    private static string Cells(GameObject ship, int slot)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        string result = zdo != null
            ? string.Join(" ", BoatSlots.Read(zdo.GetByteArray(Key(zdo, slot))).Select(Describe))
            : "FAIL: no ship";
        ModLog.Verbose($"TidyTestHooks.Cells: slot {slot}, returns {result}");
        return result;
    }

    private static string Describe(ItemDrop.ItemData item)
    {
        string name = item.m_dropPrefab != null ? item.m_dropPrefab.name : item.m_shared.m_name;
        string text = $"{name} {item.m_stack}@{item.m_gridPos.x},{item.m_gridPos.y}";
        ModLog.Verbose($"TidyTestHooks.Describe: returns {text}");
        return text;
    }

    private static int Key(ZDO zdo, int slot)
    {
        int key = slot == zdo.GetInt(BoatSlots.ShownHash) ? ZDOVars.s_items : BoatSlots.SlotHash(slot);
        ModLog.Verbose($"TidyTestHooks.Key: slot {slot}, returns {key}");
        return key;
    }

    private static bool Put(Inventory inventory, string prefab, int count, int x)
    {
        GameObject item = ObjectDB.instance.GetItemPrefab(prefab);
        bool added = false;
        if (item != null)
        {
            ItemDrop.ItemData data = item.GetComponent<ItemDrop>().m_itemData.Clone();
            data.m_dropPrefab = item;
            data.m_stack = count;
            // straight into the list: AddItem would merge the stacks, and untidy stacks are the point here
            data.m_gridPos = new Vector2i(x, 1);
            inventory.GetAllItems().Add(data);
            added = inventory.GetAllItems().Contains(data);
        }

        ModLog.Verbose($"TidyTestHooks.Put: {prefab} x{count} at {x},1, returns {added}");
        return added;
    }
}
