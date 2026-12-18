// LocalContainers.cs - builds a container that exists only on this PC (D-027): never sent to the network.

using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     A hidden GameObject with a ZNetView whose ZDO comes from ZDOPool (never added to ZDOMan, so it is never sent),
///     marked valid (prefab hash) and owned, created in ghost mode, and taken off ZNetScene's list.
/// </summary>
internal static class LocalContainers
{
    private static uint _next;

    internal static (GameObject Host, Container Container) Create(string hostName, string name, int width, int height,
        byte[] items)
    {
        ZDO zdo = ZDOPool.Create();
        zdo.m_uid = new ZDOID(ZDOMan.GetSessionID(), uint.MaxValue - ++_next);
        zdo.SetPrefab("piece_chest_wood".GetStableHashCode());
        AccessTools.Property(typeof(ZDO), "Owner").SetValue(zdo, true);
        zdo.Set(ZDOVars.s_items, items ?? new byte[0]);
        // mods that only take from chests the player built look at the creator
        zdo.Set(ZDOVars.s_creator, Game.instance.GetPlayerProfile().GetPlayerID());

        var host = new GameObject(hostName);
        host.SetActive(false);
        host.transform.position = Player.m_localPlayer.transform.position;
        ZNetView view = host.AddComponent<ZNetView>();
        view.m_persistent = false;
        Container container = host.AddComponent<Container>();
        container.m_name = name;
        container.m_width = width;
        container.m_height = height;

        ZNetView.m_initZDO = zdo;
        ZNetView.StartGhostInit();
        try
        {
            host.SetActive(true);
        }
        finally
        {
            ZNetView.FinishGhostInit();
            ZNetView.m_initZDO = null;
        }

        // ghost init does not keep it out of ZNetScene for every path: take it off the networked list, or the next
        // ZNetScene.RemoveObjects pass destroys it (its ZDO is in no sector the scene keeps)
        var instances = (Dictionary<ZDO, ZNetView>)AccessTools.Field(typeof(ZNetScene), "m_instances")
            .GetValue(ZNetScene.instance);
        bool listed = instances.Remove(zdo);
        // Container loads its items in CheckForChanges, one frame after Awake, and Load() does nothing while the
        // container is in use. The window is shown in this same frame (in use), so the items would never load:
        // load them now, before the window is shown
        bool loaded = (bool)AccessTools.Method(typeof(Container), "Load").Invoke(container, null);
        ModLog.Verbose($"LocalContainers.Create: {hostName} {width}x{height}, removed from ZNetScene {listed}, " +
                       $"items loaded now {loaded}, {container.GetInventory().NrOfItems()} stacks");
        return (host, container);
    }
}
