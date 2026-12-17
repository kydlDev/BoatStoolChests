// CraftChestServer.cs - server side of crafting from stool chests: what may be pulled, and the removal (D-033).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Core;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-033. A player with AzuCraftyBoxes asks which hidden chests of the boats near him may be used and gets their
///     contents. What the crafting mod takes out of them is sent back here and removed from the real chest, so the
///     server stays the only one that writes chests. Chests another player has open are never offered.
/// </summary>
internal static class CraftChestServer
{
    internal const string ListMessage = "BoatStoolChests_CraftList";
    internal const string ChestsMessage = "BoatStoolChests_CraftChests";
    internal const string TakeMessage = "BoatStoolChests_CraftTake";
    internal const string PutMessage = "BoatStoolChests_CraftPut";
    internal const float Range = 100f;

    internal static void Register()
    {
        bool list = KyRpc.Register(ListMessage, OnList);
        bool take = KyRpc.Register(TakeMessage, OnTake);
        bool put = KyRpc.Register(PutMessage, OnPut);
        ModLog.Verbose($"CraftChestServer.Register: list {list}, take {take}, put {put}");
    }

    /// The hidden chests of the ship that the player may pull from.
    internal static List<(int Slot, SlotSize Size, byte[] Items)> Offer(long peer, ZDOID shipId)
    {
        var offer = new List<(int, SlotSize, byte[])>();
        ZDO ship = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(shipId) : null;
        ShipLayout layout = ship != null ? VanillaChestViews.LayoutOf(ship) : null;
        if (layout != null && VanillaChestViews.Active && Near(peer, ship))
        {
            BoatLedger.Track(ship);
            offer.AddRange(Hidden(peer, ship, layout));
        }

        ModLog.Every($"CraftChestServer.Offer.{peer}", RuleLog.DetailSeconds,
            $"CraftChestServer.Offer: peer {peer}, ship {shipId}, returns {offer.Count} chests");
        return offer;
    }

    /// The chests behind the boat chest that hold something and that nobody else has open.
    private static List<(int Slot, SlotSize Size, byte[] Items)> Hidden(long peer, ZDO ship, ShipLayout layout)
    {
        var hidden = new List<(int, SlotSize, byte[])>();
        int shown = ship.GetInt(BoatSlots.ShownHash);
        // the mast view holds everything in the boat chest itself, which the crafting mod sees already
        for (int slot = 0; shown != LockBook.MastView && slot < layout.Sizes.Count; slot++)
        {
            if (slot != shown && Free(ship.m_uid, slot, peer) && !VanillaChestViews.Blocked(ship, slot))
            {
                byte[] items = ship.GetByteArray(BoatSlots.SlotHash(slot));
                if (items != null && BoatSlots.Read(items).Count > 0)
                {
                    hidden.Add((slot, layout.Sizes[slot], items));
                }
            }
        }

        ModLog.Verbose($"CraftChestServer.Hidden: peer {peer}, returns {hidden.Count} chests");
        return hidden;
    }

    /// Removes what the player's crafting used; returns how many items were removed.
    internal static int Take(long peer, ZDOID shipId, int slot, IReadOnlyList<CraftStack> taken)
    {
        int removed = 0;
        ZDO ship = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(shipId) : null;
        ShipLayout layout = ship != null ? VanillaChestViews.LayoutOf(ship) : null;
        if (layout != null && slot >= 0 && slot < layout.Sizes.Count && Near(peer, ship) &&
            slot != ship.GetInt(BoatSlots.ShownHash))
        {
            List<ItemDrop.ItemData> items = BoatSlots.Read(ship.GetByteArray(BoatSlots.SlotHash(slot)));
            foreach (CraftStack want in taken)
            {
                int left = want.Amount;
                foreach (ItemDrop.ItemData item in Enumerable.Reverse(items)
                             .Where(i => want.IsKind(CraftItems.Name(i), i.m_quality, i.m_variant)).ToList())
                {
                    int part = Mathf.Min(left, item.m_stack);
                    item.m_stack -= part;
                    left -= part;
                    removed += part;
                }
            }

            items.RemoveAll(i => i.m_stack <= 0);
            if (removed > 0)
            {
                StoolWindowServer.Store(ship, layout, slot, BoatSlots.Save(items, layout.Sizes[slot]));
                ModLog.State("stool chest used for crafting", "stored", "taken",
                    $"ship {shipId}, slot {slot}, peer {peer}, {removed} items");
            }
        }

        ModLog.Verbose($"CraftChestServer.Take: peer {peer}, ship {shipId}, slot {slot}, returns {removed}");
        return removed;
    }

    /// Items a mod stored through a stool chest; what does not fit drops as a cargo crate at the boat, never lost.
    private static void OnPut(long sender, ZPackage package)
    {
        ZDOID shipId = package.ReadZDOID();
        int slot = package.ReadInt();
        List<ItemDrop.ItemData> added = BoatSlots.Read(package.ReadByteArray());
        ZDO ship = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(shipId) : null;
        ShipLayout layout = ship != null ? VanillaChestViews.LayoutOf(ship) : null;
        if (layout != null && slot >= 0 && slot < layout.Sizes.Count && Near(sender, ship) &&
            slot != ship.GetInt(BoatSlots.ShownHash))
        {
            SlotSize size = layout.Sizes[slot];
            List<ItemDrop.ItemData> items = BoatSlots.Read(ship.GetByteArray(BoatSlots.SlotHash(slot)));
            items.AddRange(added);
            byte[] laid = BoatSlots.Layout(items, new[] { size })[0];
            List<ItemDrop.ItemData> all = BoatSlots.Read(laid);
            var kept = all.Where(i => i.m_gridPos.y < size.Height).ToList();
            var over = all.Where(i => i.m_gridPos.y >= size.Height).ToList();
            StoolWindowServer.Store(ship, layout, slot, BoatSlots.Save(kept, size));
            if (over.Count > 0)
            {
                over.ForEach(i => i.m_gridPos = new Vector2i(i.m_gridPos.x, i.m_gridPos.y - size.Height));
                CrateDropper.Drop(ship.GetPosition(),
                    new List<(byte[], int, int)> { (BoatSlots.Save(over, size), size.Width, size.Height) });
            }

            ModLog.State("stool chest filled by a mod", "stored", "added",
                $"ship {shipId}, slot {slot}, {added.Count} stacks, {over.Count} into a crate");
        }

        ModLog.Verbose($"CraftChestServer.OnPut: sender {sender}, slot {slot}, {added.Count} stacks");
    }

    private static bool Free(ZDOID shipId, int slot, long peer)
    {
        long holder = StoolWindowServer.Locks.HolderOf(shipId.ToString(), slot);
        bool free = holder == LockBook.NoHolder || holder == peer;
        ModLog.Verbose($"CraftChestServer.Free: slot {slot}, holder {holder}, returns {free}");
        return free;
    }

    private static bool Near(long peer, ZDO ship)
    {
        ZDO player = VanillaChestViews.PlayerZdo(peer);
        bool near = player != null && Vector3.Distance(player.GetPosition(), ship.GetPosition()) <= Range;
        ModLog.Verbose($"CraftChestServer.Near: peer {peer}, returns {near}");
        return near;
    }

    private static void OnList(long sender, ZPackage package)
    {
        int count = package.ReadInt();
        var chests = new List<(ZDOID Ship, int Slot, SlotSize Size, byte[] Items)>();
        for (int i = 0; i < count; i++)
        {
            ZDOID ship = package.ReadZDOID();
            chests.AddRange(Offer(sender, ship).Select(c => (ship, c.Slot, c.Size, c.Items)));
        }

        var reply = new ZPackage();
        reply.Write(chests.Count);
        foreach ((ZDOID ship, int slot, SlotSize size, byte[] items) in chests)
        {
            reply.Write(ship);
            reply.Write(slot);
            reply.Write(size.Width);
            reply.Write(size.Height);
            reply.Write(items);
        }

        bool sent = KyRpc.ToPeer(sender, ChestsMessage, reply);
        ModLog.Every($"CraftChestServer.OnList.{sender}", RuleLog.DetailSeconds,
            $"CraftChestServer.OnList: {count} ships, {chests.Count} chests, returns {sent}");
    }

    private static void OnTake(long sender, ZPackage package)
    {
        ZDOID ship = package.ReadZDOID();
        int slot = package.ReadInt();
        int count = package.ReadInt();
        var taken = new List<CraftStack>();
        for (int i = 0; i < count; i++)
        {
            taken.Add(new CraftStack(package.ReadString(), package.ReadInt(), package.ReadInt(), package.ReadInt()));
        }

        int removed = Take(sender, ship, slot, taken);
        ModLog.Verbose($"CraftChestServer.OnTake: sender {sender}, slot {slot}, {count} kinds, removed {removed}");
    }
}
