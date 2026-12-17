// CraftProxy.cs - one hidden container that stands for one stool chest towards AzuCraftyBoxes (D-033).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>Holds a copy of the chest; whatever disappears from the copy is reported to the server.</summary>
internal sealed class CraftProxy
{
    private readonly Container _container;
    private readonly GameObject _host;
    private readonly ZDOID _ship;
    private readonly int _slot;
    private byte[] _bytes;
    private List<CraftStack> _held = new();
    private bool _loading;

    private CraftProxy(ZDOID ship, int slot, GameObject host, Container container)
    {
        _ship = ship;
        _slot = slot;
        _host = host;
        _container = container;
        ModLog.Verbose($"CraftProxy: ship {ship}, slot {slot}");
    }

    /// The containers that stand for stool chests (nobody may open them by hand).
    internal static HashSet<Container> Proxies { get; } = new();

    internal static CraftProxy Create(ZDOID ship, int slot, int width, int height)
    {
        CraftProxy proxy = null;
        // the name of a vanilla chest: mods filter by prefab name
        (GameObject host, Container container) = LocalContainers.Create("piece_chest_wood(Clone)", "Stool chest",
            width, height, null);
        if (container != null && container.GetInventory() != null)
        {
            proxy = new CraftProxy(ship, slot, host, container);
            container.GetInventory().m_onChanged += proxy.OnChanged;
            proxy.MakeFindable();
            AzuBoxes.Add(container);
        }

        ModLog.Verbose($"CraftProxy.Create: slot {slot}, returns {proxy != null}");
        return proxy;
    }

    /// Mods that search for chests with physics find a small trigger on the piece layer; no player can open it.
    private void MakeFindable()
    {
        _host.layer = LayerMask.NameToLayer("piece");
        BoxCollider box = _host.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(0.1f, 0.1f, 0.1f);
        Proxies.Add(_container);
        ModLog.Verbose($"CraftProxy.MakeFindable: slot {_slot}, layer {_host.layer}");
    }

    /// Takes over the chest's content as the server has it now.
    internal void Show(byte[] items)
    {
        if (_bytes == null || !_bytes.SequenceEqual(items))
        {
            _loading = true;
            _bytes = items;
            _host.GetComponent<ZNetView>().GetZDO().Set(ZDOVars.s_items, items);
            _container.GetInventory().Load(new ZPackage(items));
            _held = CraftItems.Count(_container.GetInventory().GetAllItems());
            _loading = false;
            ModLog.Verbose($"CraftProxy.Show: slot {_slot}, {_held.Count} kinds");
        }
    }

    internal void Follow()
    {
        ZDO ship = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(_ship) : null;
        if (ship != null && _host != null)
        {
            // under the hull: the trigger is never in the way of the player's aim
            _host.transform.position = ship.GetPosition() + Vector3.down;
        }

        ModLog.Every($"CraftProxy.Follow.{_slot}", 30d, $"CraftProxy.Follow: slot {_slot}, ship {ship != null}");
    }

    internal void Remove()
    {
        if (_container != null)
        {
            Proxies.Remove(_container);
            AzuBoxes.Remove(_container);
        }

        if (_host != null)
        {
            Object.Destroy(_host);
        }

        ModLog.Verbose($"CraftProxy.Remove: slot {_slot}");
    }

    /// A mod stored items into the chest (quick stacking, auto store): the real chest gets them, with their data.
    private void SendPut(List<CraftStack> added)
    {
        var inventory = new Inventory("BoatStoolChests.put", null, 8, 8);
        foreach (CraftStack stack in added)
        {
            ItemDrop.ItemData sample = _container.GetInventory().GetAllItems()
                .FirstOrDefault(i => stack.IsKind(CraftItems.Name(i), i.m_quality, i.m_variant));
            if (sample != null)
            {
                ItemDrop.ItemData copy = sample.Clone();
                copy.m_stack = stack.Amount;
                copy.m_gridPos = new Vector2i(inventory.GetAllItems().Count % 8, inventory.GetAllItems().Count / 8);
                inventory.GetAllItems().Add(copy);
            }
        }

        var items = new ZPackage();
        inventory.Save(items);
        var package = new ZPackage();
        package.Write(_ship);
        package.Write(_slot);
        package.Write(items.GetArray());
        KyRpc.ToServer(CraftChestServer.PutMessage, package);
        ModLog.Verbose($"CraftProxy.SendPut: slot {_slot}, {added.Count} kinds added");
    }

    private void OnChanged()
    {
        if (_loading)
        {
            ModLog.Verbose($"CraftProxy.OnChanged: slot {_slot}, loading {_loading}");
            return;
        }

        List<CraftStack> now = CraftItems.Count(_container.GetInventory().GetAllItems());
        List<CraftStack> gone = CraftStack.Missing(_held, now);
        List<CraftStack> added = CraftStack.Missing(now, _held);
        _held = now;
        if (added.Count > 0)
        {
            SendPut(added);
        }

        if (gone.Count > 0)
        {
            var package = new ZPackage();
            package.Write(_ship);
            package.Write(_slot);
            package.Write(gone.Count);
            foreach (CraftStack taken in gone)
            {
                package.Write(taken.Prefab);
                package.Write(taken.Quality);
                package.Write(taken.Variant);
                package.Write(taken.Amount);
            }

            KyRpc.ToServer(CraftChestServer.TakeMessage, package);
        }

        ModLog.Verbose($"CraftProxy.OnChanged: slot {_slot}, {gone.Count} kinds taken");
    }
}
