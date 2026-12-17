// VanillaViewTestHooks.cs - DrakesTestLab hooks for idea S1: the boat chest shows the stool chest of the opener.

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Testing.TestHooks;

/// <summary>
///     Hooks for the server-only stool chests (D-022): fill the slots, force the view a player gets, open the boat
///     chest as the local player, change what is shown and read the whole state of the ship ZDO back.
/// </summary>
internal static class VanillaViewTestHooks
{
    /// Boat chest 3 Stone, stool 0 7 Wood, nothing shown but the boat chest: "filled".
    [TestHook("BoatStoolChests.s1.fill")]
    private static string Fill(GameObject ship)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        string result = "FAIL: no ship";
        if (zdo != null)
        {
            zdo.SetOwner(ZDOMan.GetSessionID());
            zdo.Set(ZDOVars.s_items, Pack("Stone", 3));
            zdo.Set(BoatSlots.StoolHash(0), Pack("Wood", 7));
            zdo.Set(BoatSlots.ShownHash, BoatSlots.ShowsBoat);
            result = "filled";
        }

        ModLog.Verbose($"VanillaViewTestHooks.Fill: returns {result}");
        return result;
    }

    /// The next opens of player who (me or part of a peer name) get view (0 boat, k + 1 stool k, -1 mast): "forced".
    [TestHook("BoatStoolChests.s1.force")]
    private static string Force(string who, int view)
    {
        long uid = who == "me" ? ZDOMan.GetSessionID() : 0L;
        ZNetPeer peer = ZNet.instance.GetPeers().FirstOrDefault(p => p.m_playerName.Contains(who));
        if (peer != null)
        {
            uid = peer.m_uid;
        }

        string result = uid != 0L
            ? $"forced {uid} view {view}"
            : "FAIL: peers " +
              string.Join("|", ZNet.instance.GetPeers().Select(p => p.m_playerName));
        if (uid != 0L)
        {
            VanillaChestViews.Force(uid, view);
        }

        ModLog.Verbose($"VanillaViewTestHooks.Force: returns {result}");
        return result;
    }

    /// The local player opens the boat chest the way E does, then the window is closed again: "opened".
    [TestHook("BoatStoolChests.s1.openLocal")]
    private static string OpenLocal(GameObject ship)
    {
        Container chest = ship != null ? ship.GetComponentInChildren<Container>(true) : null;
        string result = "FAIL: no chest or player";
        if (chest != null && Player.m_localPlayer != null)
        {
            if (!Player.m_localPlayer.IsAttached())
            {
                Vector3 at = chest.transform.position + Vector3.up * 0.5f;
                Player.m_localPlayer.transform.position = at;
                // the body too, or the next physics step puts the player back and the chest window closes
                Rigidbody body = Player.m_localPlayer.GetComponent<Rigidbody>();
                body.position = at;
                body.linearVelocity = Vector3.zero;
            }

            chest.Interact(Player.m_localPlayer, false, false);
            result = "opened";
        }

        ModLog.Verbose($"VanillaViewTestHooks.OpenLocal: returns {result}");
        return result;
    }

    /// Closes the inventory window (the player closes the chest): "closed".
    [TestHook("BoatStoolChests.s1.close")]
    private static string Close()
    {
        if (InventoryGui.instance != null)
        {
            InventoryGui.instance.Hide();
        }

        ModLog.Verbose("VanillaViewTestHooks.Close: returns closed");
        return "closed";
    }

    /// Takes count of prefab out of what the boat chest shows (a player took them): "took 2 Wood".
    [TestHook("BoatStoolChests.s1.take")]
    private static string Take(GameObject ship, string prefab, int count)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        string result = "FAIL: no ship";
        if (zdo != null)
        {
            List<ItemDrop.ItemData> items = BoatSlots.Read(zdo.GetByteArray(ZDOVars.s_items));
            ItemDrop.ItemData item = items.FirstOrDefault(i => i.m_dropPrefab != null && i.m_dropPrefab.name == prefab);
            if (item != null)
            {
                item.m_stack -= count;
                items.RemoveAll(i => i.m_stack <= 0);
                zdo.SetOwner(ZDOMan.GetSessionID());
                zdo.Set(ZDOVars.s_items, BoatSlots.Layout(items, new[]
                {
                    new SlotSize(8, 8)
                })[0]);
                result = $"took {count} {prefab}";
            }
        }

        ModLog.Verbose($"VanillaViewTestHooks.Take: returns {result}");
        return result;
    }

    /// Everything the ship ZDO holds: "shown 1 | view Wood 7 | boat Stone 3 | stool0 - | stool1 - | stool2 -".
    [TestHook("BoatStoolChests.s1.state")]
    private static string State(GameObject ship)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        string result = "FAIL: no ship";
        if (zdo != null)
        {
            var parts = new List<string>
            {
                $"shown {zdo.GetInt(BoatSlots.ShownHash)}",
                "view " + Describe(zdo.GetByteArray(ZDOVars.s_items)),
                "boat " + Describe(zdo.GetByteArray(BoatSlots.SlotHash(0)))
            };
            for (int s = 0; s < 3; s++)
            {
                parts.Add($"stool{s} " + Describe(zdo.GetByteArray(BoatSlots.StoolHash(s))));
            }

            result = string.Join(" | ", parts);
        }

        ModLog.Verbose($"VanillaViewTestHooks.State: returns {result}");
        return result;
    }

    private static string Describe(byte[] bytes)
    {
        List<ItemDrop.ItemData> items = BoatSlots.Read(bytes);
        string text = items.Count == 0
            ? "-"
            : string.Join(" ", items.GroupBy(i => i.m_dropPrefab.name)
                .OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Sum(i => i.m_stack)}"));
        ModLog.Verbose($"VanillaViewTestHooks.Describe: returns {text}");
        return text;
    }

    private static byte[] Pack(string prefab, int count)
    {
        var inventory = new Inventory("s1", null, 8, 8);
        inventory.AddItem(ZNetScene.instance.GetPrefab(prefab), count);
        var package = new ZPackage();
        inventory.Save(package);
        ModLog.Verbose($"VanillaViewTestHooks.Pack: {count} {prefab}, returns {package.Size()} bytes");
        return package.GetArray();
    }

    /// Three different stacks in each of the three hidden stool chests (nine in all, the boat chest empty): "nine
    /// stacks".
    [TestHook("BoatStoolChests.s1.fillNine")]
    private static string FillNine(GameObject ship)
    {
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        string result = "FAIL: no ship";
        if (zdo != null)
        {
            zdo.SetOwner(ZDOMan.GetSessionID());
            zdo.Set(ZDOVars.s_items, PackMany());
            zdo.Set(BoatSlots.StoolHash(0), PackMany("Wood", "Stone", "Resin"));
            zdo.Set(BoatSlots.StoolHash(1), PackMany("Flint", "Coal", "Feathers"));
            zdo.Set(BoatSlots.StoolHash(2), PackMany("LeatherScraps", "DeerHide", "Coins"));
            zdo.Set(BoatSlots.ShownHash, BoatSlots.ShowsBoat);
            result = "nine stacks";
        }

        ModLog.Verbose($"VanillaViewTestHooks.FillNine: returns {result}");
        return result;
    }

    private static byte[] PackMany(params string[] prefabs)
    {
        var inventory = new Inventory("s1", null, 8, 8);
        foreach (string prefab in prefabs)
        {
            inventory.AddItem(ZNetScene.instance.GetPrefab(prefab), 5);
        }

        var package = new ZPackage();
        inventory.Save(package);
        ModLog.Verbose($"VanillaViewTestHooks.PackMany: {prefabs.Length} stacks, returns {package.Size()} bytes");
        return package.GetArray();
    }

    /// Forgets every forced view (a test that forced views ends with this): "unforced".
    [TestHook("BoatStoolChests.s1.unforce")]
    private static string Unforce()
    {
        VanillaChestViews.ClearForced();
        ModLog.Verbose("VanillaViewTestHooks.Unforce: returns unforced");
        return "unforced";
    }
}
