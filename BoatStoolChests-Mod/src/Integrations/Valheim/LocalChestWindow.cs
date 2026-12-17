// LocalChestWindow.cs - a chest window that exists only on this PC (stage A of D-027): the game's own inventory UI
// over a container that is never sent to the network.

using System;
using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-027 stage A. The game's InventoryGui only shows a Container whose ZNetView owns a valid ZDO. This builds one
///     on this PC only: a hidden GameObject with a ZNetView whose ZDO comes from ZDOPool (never added to ZDOMan, so it
///     is never sent), marked valid (prefab hash) and owned, created in ghost mode (ZNetScene does not list it). The
///     object follows the player, so the inventory's auto-close distance never closes it. Every change of the items
///     calls <see cref="Changed" />; closing the window calls <see cref="Closed" /> and removes the object.
/// </summary>
internal static class LocalChestWindow
{
    private static GameObject _host;
    private static uint _next;

    /// The open window's container (null when none is open).
    internal static Container Chest { get; private set; }

    /// True while the mod itself changes the items (a push from the server): nothing is reported.
    internal static bool Muted { get; set; }

    /// The items after every change (saved inventory bytes).
    internal static event Action<byte[]> Changed;

    /// The window was closed.
    internal static event Action Closed;

    /// Opens a window with the given name, size and items (saved inventory bytes, may be null); true when shown.
    internal static bool Open(string name, int width, int height, byte[] items)
    {
        Close();
        bool shown = false;
        if (Player.m_localPlayer != null && InventoryGui.instance != null && ZDOMan.instance != null)
        {
            ZDO zdo = ZDOPool.Create();
            zdo.m_uid = new ZDOID(ZDOMan.GetSessionID(), uint.MaxValue - ++_next);
            zdo.SetPrefab("piece_chest_wood".GetStableHashCode());
            AccessTools.Property(typeof(ZDO), "Owner").SetValue(zdo, true);
            zdo.Set(ZDOVars.s_items, items ?? new byte[0]);

            _host = new GameObject("BoatStoolChests.LocalChest");
            _host.SetActive(false);
            _host.transform.position = Player.m_localPlayer.transform.position;
            ZNetView view = _host.AddComponent<ZNetView>();
            view.m_persistent = false;
            Chest = _host.AddComponent<Container>();
            Chest.m_name = name;
            Chest.m_width = width;
            Chest.m_height = height;
            _host.AddComponent<LocalChestFollower>();

            ZNetView.m_initZDO = zdo;
            ZNetView.StartGhostInit();
            try
            {
                _host.SetActive(true);
            }
            finally
            {
                ZNetView.FinishGhostInit();
                ZNetView.m_initZDO = null;
            }

            // ghost init does not keep it out of ZNetScene for every path: take it off the networked list, or the next
            // ZNetScene.RemoveObjects pass destroys it (its ZDO is in no sector the scene keeps)
            var instances =
                (Dictionary<ZDO, ZNetView>)AccessTools.Field(typeof(ZNetScene), "m_instances")
                    .GetValue(ZNetScene.instance);
            bool listed = instances.Remove(zdo);
            ModLog.Verbose($"LocalChestWindow.Open: removed from ZNetScene instances {listed}");

            Inventory inventory = Chest.GetInventory();
            if (inventory != null)
            {
                inventory.m_onChanged += OnChanged;
                InventoryGui.instance.Show(Chest);
                shown = true;
            }
        }

        ModLog.Verbose($"LocalChestWindow.Open: {name} {width}x{height}, returns {shown}");
        return shown;
    }

    /// Closes the window (if open) and removes its object.
    internal static void Close()
    {
        bool had = _host != null;
        if (had)
        {
            if (InventoryGui.instance != null && InventoryGui.IsVisible())
            {
                InventoryGui.instance.Hide();
            }

            Object.Destroy(_host);
            _host = null;
            Chest = null;
            Closed?.Invoke();
        }

        ModLog.Verbose($"LocalChestWindow.Close: had a window {had}");
    }

    /// The saved bytes of the window's items (empty when no window is open).
    internal static byte[] Items()
    {
        var package = new ZPackage();
        Chest?.GetInventory()?.Save(package);
        byte[] bytes = Chest != null ? package.GetArray() : new byte[0];
        ModLog.Verbose($"LocalChestWindow.Items: returns {bytes.Length} bytes");
        return bytes;
    }

    private static void OnChanged()
    {
        if (Muted)
        {
            ModLog.Verbose($"LocalChestWindow.OnChanged: muted {Muted}, change not reported");
            return;
        }

        byte[] bytes = Items();
        Changed?.Invoke(bytes);
        ModLog.Verbose($"LocalChestWindow.OnChanged: {bytes.Length} bytes");
    }

    /// Called by the follower when the game closed the window (Esc, Tab, another chest).
    internal static void ClosedByGame()
    {
        ModLog.Verbose(
            $"LocalChestWindow.ClosedByGame: the game hid the window of {(Chest != null ? Chest.m_name : "none")}, " +
            $"removing it");
        Close();
    }
}

/// <summary>Keeps the local window's object at the player and notices when the game closed the window.</summary>
internal sealed class LocalChestFollower : MonoBehaviour
{
    private bool _seenOpen;

    private void Update()
    {
        if (Player.m_localPlayer != null)
        {
            transform.position = Player.m_localPlayer.transform.position;
        }

        bool open = InventoryGui.instance != null && InventoryGui.IsVisible() &&
                    InventoryGui.instance.IsContainerOpen();
        if (open)
        {
            _seenOpen = true;
        }
        else if (_seenOpen)
        {
            LocalChestWindow.ClosedByGame();
        }

        ModLog.Every("LocalChestFollower.Update", 5f, $"LocalChestFollower.Update: open {open}, seen open {_seenOpen}");
    }

    private void OnDestroy()
    {
        ModLog.Verbose($"LocalChestFollower.OnDestroy: seen open {_seenOpen}, by {Environment.StackTrace}");
    }
}
