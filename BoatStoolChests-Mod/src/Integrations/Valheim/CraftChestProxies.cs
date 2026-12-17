// CraftChestProxies.cs - client side of crafting from stool chests: keeps the hidden containers current (D-033).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Configuration;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-033. While the option is on, every stool chest the server offers is put into a hidden container that only this
///     PC has and that is handed to AzuCraftyBoxes. When the crafting mod takes items out of it, the difference is sent
///     to the server, which removes it from the real chest.
/// </summary>
internal sealed class CraftChestProxies : MonoBehaviour
{
    private const float Interval = 0.5f;
    private readonly Dictionary<(ZDOID, int), CraftProxy> _proxies = new();
    private float _next;
    private bool _registered;

    internal static CraftChestProxies Instance { get; private set; }

    internal int Count => _proxies.Count;

    private void Awake()
    {
        Instance = this;
        _registered = KyRpc.Register(CraftChestServer.ChestsMessage, OnChests);
        ModLog.Verbose($"CraftChestProxies.Awake: registered {_registered}");
    }

    private void Update()
    {
        bool on = ModSettings.StoolCraftingOn && AzuBoxes.Present;
        foreach (CraftProxy proxy in _proxies.Values)
        {
            proxy.Follow();
        }

        if (Time.time >= _next && Player.m_localPlayer != null)
        {
            _next = Time.time + Interval;
            if (on)
            {
                Ask();
            }
            else
            {
                Clear();
            }
        }

        ModLog.Every("CraftChestProxies.Update", 10d, $"CraftChestProxies.Update: on {on}, {_proxies.Count} chests");
    }

    private void OnDestroy()
    {
        Clear();
        Instance = null;
        ModLog.Verbose($"CraftChestProxies.OnDestroy: left {_proxies.Count}");
    }

    private void Ask()
    {
        Vector3 at = Player.m_localPlayer.transform.position;
        var ships = Ship.Instances.OfType<Ship>()
            .Where(s => Vector3.Distance(s.transform.position, at) <= CraftChestServer.Range)
            .Select(s => s.GetComponent<ZNetView>()?.GetZDO()).Where(z => z != null).Select(z => z.m_uid).ToList();
        if (ships.Count == 0)
        {
            Clear();
        }
        else
        {
            var package = new ZPackage();
            package.Write(ships.Count);
            ships.ForEach(package.Write);
            KyRpc.ToServer(CraftChestServer.ListMessage, package);
        }

        ModLog.Every("CraftChestProxies.Ask", 10d, $"CraftChestProxies.Ask: {ships.Count} ships near");
    }

    private void OnChests(long sender, ZPackage package)
    {
        var offered = new HashSet<(ZDOID, int)>();
        int count = package.ReadInt();
        for (int i = 0; i < count; i++)
        {
            ZDOID ship = package.ReadZDOID();
            int slot = package.ReadInt();
            int width = package.ReadInt();
            int height = package.ReadInt();
            byte[] items = package.ReadByteArray();
            if (ModSettings.StoolCraftingOn && AzuBoxes.Present)
            {
                offered.Add((ship, slot));
                if (!_proxies.TryGetValue((ship, slot), out CraftProxy proxy))
                {
                    proxy = CraftProxy.Create(ship, slot, width, height);
                    if (proxy != null)
                    {
                        _proxies[(ship, slot)] = proxy;
                    }
                }

                proxy?.Show(items);
            }
        }

        foreach ((ZDOID, int) gone in _proxies.Keys.Where(k => !offered.Contains(k)).ToList())
        {
            _proxies[gone].Remove();
            _proxies.Remove(gone);
        }

        ModLog.Every("CraftChestProxies.OnChests", 10d,
            $"CraftChestProxies.OnChests: from {sender}, {count} offered, {_proxies.Count} kept");
    }

    private void Clear()
    {
        int removed = _proxies.Count;
        foreach (CraftProxy proxy in _proxies.Values)
        {
            proxy.Remove();
        }

        _proxies.Clear();
        if (removed > 0)
        {
            ModLog.Verbose($"CraftChestProxies.Clear: {removed} chests removed");
        }
    }
}
