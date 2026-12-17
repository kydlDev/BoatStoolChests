// StoolWindowServer.cs - server side of the stool windows (D-027 stages B and C): locks, reads, saves, live pushes.

using System;
using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Core;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-027 / D-028. A player with the mod opens a stool chest (or the mast overview) in a window on their own PC and
///     asks the server over KyRpc. The server keeps the chests: one holder per chest (<see cref="LockBook" />), every
///     change the window reports is written at once and recorded in the journal as legitimate (D-025). A holder whose
///     chest changed behind the window's back (a crafting mod, the boat chest) gets the new items pushed. The game's
///     own boat chest and this window never mix: a held chest refuses the vanilla view (VanillaChestViews) and a chest
///     the vanilla view shows while a player uses it is refused here. The overview takes every chest that is free.
/// </summary>
internal static class StoolWindowServer
{
    internal const string OpenMessage = "BoatStoolChests_Open";
    internal const string SaveMessage = "BoatStoolChests_Save";
    internal const string CloseMessage = "BoatStoolChests_Close";
    internal const string OpenedMessage = "BoatStoolChests_Opened";
    internal const string UpdateMessage = "BoatStoolChests_Update";
    private const float MaxDistance = 60f;

    internal static readonly LockBook Locks = new();

    /// Peers that tests pretend to be: they are never seen as gone and get no network messages.
    internal static readonly HashSet<long> Pretended = new();

    private static readonly Dictionary<string, ZDOID> Ships = new();
    private static readonly Dictionary<long, (ZDOID Ship, int View)> Viewers = new();

    /// The number of windows open on the server's books.
    internal static int OpenWindows => Viewers.Count;

    /// Registers the requests of the clients; called when the feature starts.
    internal static void Register()
    {
        bool open = KyRpc.Register(OpenMessage, OnOpen);
        bool save = KyRpc.Register(SaveMessage, OnSave);
        bool close = KyRpc.Register(CloseMessage, OnClose);
        ModLog.Verbose($"StoolWindowServer.Register: open {open}, save {save}, close {close}");
    }

    /// A new world: locks and viewers belong to the old session.
    internal static void ResetForWorld()
    {
        int viewers = Viewers.Count;
        Locks.Clear();
        Viewers.Clear();
        Ships.Clear();
        ModLog.Verbose($"StoolWindowServer.ResetForWorld: {viewers} viewers forgotten");
    }

    /// Answers a request to open view (a chest slot, or -1 for the mast overview) of the ship.
    internal static WindowOpening Open(long peer, ZDOID shipId, int view)
    {
        ZDO ship = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(shipId) : null;
        ShipLayout layout = ship != null ? VanillaChestViews.LayoutOf(ship) : null;
        WindowOpening result;
        if (!VanillaChestViews.Active || ZNet.instance == null || !ZNet.instance.IsServer())
        {
            result = WindowOpening.Refused("The server does not run the stool chests.");
        }
        else if (layout == null)
        {
            result = WindowOpening.Refused("This is not a boat with stool chests.");
        }
        else if (view != LockBook.MastView && (view < 1 || view >= layout.Sizes.Count))
        {
            result = WindowOpening.Refused($"The boat has no chest {view}.");
        }
        else if (!Near(peer, ship))
        {
            result = WindowOpening.Refused("You are too far from the boat.");
        }
        else
        {
            result = OpenChecked(peer, ship, layout, view);
        }

        ModLog.Verbose($"StoolWindowServer.Open: peer {peer}, ship {shipId}, view {view}, returns {result.Describe()}");
        return result;
    }

    private static WindowOpening OpenChecked(long peer, ZDO ship, ShipLayout layout, int view)
    {
        BoatLedger.Track(ship);
        string key = ship.m_uid.ToString();
        Ships[key] = ship.m_uid;
        WindowOpening result;
        if (VanillaChestViews.Blocked(ship, view))
        {
            result = WindowOpening.Refused("A chest of this boat lost items, an admin restores it first (F6).");
        }
        else
        {
            List<int> wanted = view == LockBook.MastView
                ? Enumerable.Range(0, layout.Sizes.Count).ToList()
                : new List<int> { view };
            var taken = wanted.Where(s => !Busy(ship, s) && Locks.TryAcquire(key, s, peer)).ToList();
            if (taken.Count == 0)
            {
                result = WindowOpening.Refused(Unavailable(ship, view));
            }
            else
            {
                Viewers[peer] = (ship.m_uid, view);
                result = WindowOpening.Shown(view, Sections(ship, layout, taken), wanted.Count - taken.Count);
            }
        }

        ModLog.Verbose($"StoolWindowServer.OpenChecked: peer {peer}, view {view}, returns {result.Describe()}");
        return result;
    }

    /// Why no chest of the wanted view could be taken.
    private static string Unavailable(ZDO ship, int view)
    {
        string text = "Another player uses this chest.";
        if (view == LockBook.MastView)
        {
            text = "Every chest of this boat is in use by other players.";
        }
        else if (Busy(ship, view))
        {
            text = "Another player has the boat chest open.";
        }

        ModLog.Verbose($"StoolWindowServer.Unavailable: view {view}, returns {text}");
        return text;
    }

    private static List<WindowSection> Sections(ZDO ship, ShipLayout layout, List<int> slots)
    {
        List<byte[]> bytes = SlotBytes(ship, layout);
        var sections = new List<WindowSection>();
        foreach (int slot in slots)
        {
            SlotSize size = layout.Sizes[slot];
            sections.Add(new WindowSection(slot, size.Width, size.Height, Fit(bytes[slot], size)));
        }

        ModLog.Verbose($"StoolWindowServer.Sections: returns {sections.Count} sections");
        return sections;
    }

    /// Saves the items of a chest the player holds; false when the player does not hold it or it is in use.
    internal static bool Save(long peer, ZDOID shipId, int slot, byte[] items)
    {
        ZDO ship = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(shipId) : null;
        ShipLayout layout = ship != null ? VanillaChestViews.LayoutOf(ship) : null;
        bool saved = false;
        if (layout != null && slot >= 0 && slot < layout.Sizes.Count &&
            Locks.HolderOf(shipId.ToString(), slot) == peer && !Busy(ship, slot) && Parses(items))
        {
            SlotSize room = slot == ship.GetInt(BoatSlots.ShownHash) ? layout.Sizes[0] : layout.Sizes[slot];
            if (Fits(items, room))
            {
                Write(ship, layout, slot, items);
                PushToHolders(ship, layout, slot, peer);
                saved = true;
            }
            else
            {
                // a chest never grows: the intake is refused and the player' window goes back to what the chest holds
                ModLog.Warn($"StoolWindowServer.Save: peer {peer}, slot {slot} refused, the items do not fit " +
                            $"{room.Width}x{room.Height} cells");
                SendUpdate(peer, ship, layout, slot);
            }
        }

        ModLog.Verbose($"StoolWindowServer.Save: peer {peer}, ship {shipId}, slot {slot}, returns {saved}");
        return saved;
    }

    /// True when every stack sits inside the cells of the chest (a chest has no more cells than its size).
    private static bool Fits(byte[] items, SlotSize size)
    {
        bool fits = BoatSlots.Read(items).All(i => i.m_gridPos.x >= 0 && i.m_gridPos.x < size.Width &&
                                                   i.m_gridPos.y >= 0 && i.m_gridPos.y < size.Height);
        ModLog.Verbose($"StoolWindowServer.Fits: size {size.Width}x{size.Height}, returns {fits}");
        return fits;
    }

    private static void Write(ZDO ship, ShipLayout layout, int slot, byte[] items)
    {
        int shown = ship.GetInt(BoatSlots.ShownHash);
        SlotSize size = layout.Sizes[slot];
        if (shown == LockBook.MastView)
        {
            List<List<ItemDrop.ItemData>> slots = BoatSlots.ReadAll(ship, layout.Sizes);
            slots[slot] = BoatSlots.Read(Fit(items, size));
            BoatSlots.WriteAll(ship, layout.Sizes, slots);
        }
        else
        {
            ship.SetOwner(ZDOMan.GetSessionID());
            ship.Set(slot == shown ? ZDOVars.s_items : BoatSlots.SlotHash(slot),
                Fit(items, slot == shown ? layout.Sizes[0] : size));
        }

        if (slot == shown)
        {
            BoatLedger.ConfirmShown(ship);
        }
        else
        {
            BoatLedger.Confirm(ship, new[] { slot });
        }

        ModLog.Verbose($"StoolWindowServer.Write: ship {ship.m_uid}, slot {slot}, shown {shown}");
    }

    /// Server code changed a chest: stored, and whoever has it open gets the new content.
    internal static void Store(ZDO ship, ShipLayout layout, int slot, byte[] items)
    {
        Write(ship, layout, slot, items);
        PushToHolders(ship, layout, slot, LockBook.NoHolder);
        ModLog.Verbose($"StoolWindowServer.Store: ship {ship.m_uid}, slot {slot}");
    }

    /// The player closed the window: everything they held on the boat is free again.
    internal static void Close(long peer, ZDOID shipId)
    {
        List<int> freed = Locks.ReleaseShip(shipId.ToString(), peer);
        Viewers.Remove(peer);
        TidyFreed(shipId, freed);
        Rebalance(shipId);
        ModLog.Verbose($"StoolWindowServer.Close: peer {peer}, ship {shipId}, {freed.Count} chests freed");
    }

    /// True while a player has the mast overview of the ship open (nothing is tidied then, D-010).
    internal static bool HasOverview(ZDOID shipId)
    {
        bool open = Viewers.Values.Any(v => v.Ship == shipId && v.View == LockBook.MastView);
        ModLog.Every($"StoolWindowServer.HasOverview.{shipId}", RuleLog.DetailSeconds,
            $"StoolWindowServer.HasOverview: ship {shipId}, returns {open}");
        return open;
    }

    /// D-010: the chests just freed are tidied, unless an overview of the boat is still open (it takes them over).
    private static void TidyFreed(ZDOID shipId, List<int> freed)
    {
        ZDO ship = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(shipId) : null;
        ShipLayout layout = ship != null ? VanillaChestViews.LayoutOf(ship) : null;
        int tidied = 0;
        if (layout != null && !HasOverview(shipId))
        {
            tidied = freed.Count(slot => !Busy(ship, slot) && ChestTidier.Tidy(ship, layout, slot));
        }

        ModLog.Verbose($"StoolWindowServer.TidyFreed: ship {shipId}, {freed.Count} freed, returns {tidied} tidied");
    }

    /// Twice a second: chests held by players who left are freed, and overviews take over what is free now.
    internal static void Tick(ICollection<long> connected)
    {
        if (Locks.HasAny || Viewers.Count > 0)
        {
            HashSet<long> alive = new(connected.Concat(Pretended));
            foreach (long gone in Viewers.Keys.Where(p => !alive.Contains(p)).ToList())
            {
                Close(gone, Viewers[gone].Ship);
            }

            Locks.ReleaseGone(alive);

            foreach (ZDOID ship in Viewers.Values.Select(v => v.Ship).Distinct().ToList())
            {
                Rebalance(ship);
            }

            ModLog.Every("StoolWindowServer.Tick", RuleLog.DetailSeconds,
                $"StoolWindowServer.Tick: {Viewers.Count} windows open");
        }
    }

    /// The shown chest of the boat changed behind the windows' backs (a crafting mod, a vanilla player): holders of the
    /// chest get the new items.
    internal static void ShownChanged(ZDO ship)
    {
        ShipLayout layout = VanillaChestViews.LayoutOf(ship);
        if (layout != null && Viewers.Any(v => v.Value.Ship == ship.m_uid))
        {
            int shown = ship.GetInt(BoatSlots.ShownHash);
            IEnumerable<int> changed = shown == LockBook.MastView
                ? Enumerable.Range(0, layout.Sizes.Count)
                : new[] { shown };
            foreach (int slot in changed)
            {
                PushToHolders(ship, layout, slot, LockBook.NoHolder);
            }
        }

        ModLog.Every("StoolWindowServer.ShownChanged", RuleLog.DetailSeconds,
            $"StoolWindowServer.ShownChanged: ship {ship.m_uid}");
    }

    /// Overviews take over the chests that are free now (the other holder closed, a vanilla player left the chest).
    private static void Rebalance(ZDOID shipId)
    {
        ZDO ship = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(shipId) : null;
        ShipLayout layout = ship != null ? VanillaChestViews.LayoutOf(ship) : null;
        int taken = 0;
        if (layout != null)
        {
            string key = shipId.ToString();
            var overviews = Viewers.Where(v => v.Value.Ship == shipId && v.Value.View == LockBook.MastView)
                .Select(v => v.Key).ToList();
            foreach (long viewer in overviews)
            {
                for (int slot = 0; slot < layout.Sizes.Count; slot++)
                {
                    if (Locks.HolderOf(key, slot) == LockBook.NoHolder && !Busy(ship, slot) &&
                        Locks.TryAcquire(key, slot, viewer))
                    {
                        taken++;
                        SendUpdate(viewer, ship, layout, slot);
                    }
                }
            }
        }

        if (taken > 0)
        {
            ModLog.Verbose($"StoolWindowServer.Rebalance: ship {shipId}, {taken} chests taken over");
        }
    }

    private static void PushToHolders(ZDO ship, ShipLayout layout, int slot, long except)
    {
        string key = ship.m_uid.ToString();
        var viewers = Viewers.Where(v => v.Key != except && v.Value.Ship == ship.m_uid).Select(v => v.Key)
            .ToList();
        var holders = viewers.Where(v => Locks.HolderOf(key, slot) == v).ToList();
        foreach (long viewer in holders)
        {
            SendUpdate(viewer, ship, layout, slot);
        }

        ModLog.Verbose($"StoolWindowServer.PushToHolders: slot {slot}, returns {holders.Count} updates sent");
    }

    private static void SendUpdate(long viewer, ZDO ship, ShipLayout layout, int slot)
    {
        var package = new ZPackage();
        package.Write(ship.m_uid);
        package.Write(slot);
        package.Write(Fit(SlotBytes(ship, layout)[slot], layout.Sizes[slot]));
        bool sent = Pretended.Contains(viewer) || KyRpc.ToPeer(viewer, UpdateMessage, package);
        ModLog.Verbose($"StoolWindowServer.SendUpdate: viewer {viewer}, slot {slot}, returns {sent}");
    }

    /// The items of every chest, one saved inventory each, as the boat keeps them now.
    private static List<byte[]> SlotBytes(ZDO ship, ShipLayout layout)
    {
        int shown = ship.GetInt(BoatSlots.ShownHash);
        var bytes = new List<byte[]>();
        if (shown == LockBook.MastView)
        {
            bytes.AddRange(BoatSlots.Layout(BoatSlots.ReadAll(ship, layout.Sizes).SelectMany(s => s).ToList(),
                layout.Sizes));
        }
        else
        {
            for (int s = 0; s < layout.Sizes.Count; s++)
            {
                bytes.Add(ship.GetByteArray(s == shown ? ZDOVars.s_items : BoatSlots.SlotHash(s)));
            }
        }

        ModLog.Verbose($"StoolWindowServer.SlotBytes: ship {ship.m_uid}, shown {shown}, returns {bytes.Count} chests");
        return bytes;
    }

    /// The saved items, laid out again when some sit beyond the chest's width or rows (the boat chest and the stools
    /// differ, and items added by code land in the bottom row of a bigger grid): the window must not grow rows.
    private static byte[] Fit(byte[] bytes, SlotSize size)
    {
        List<ItemDrop.ItemData> items = BoatSlots.Read(bytes);
        byte[] fitted = bytes != null && items.All(i => i.m_gridPos.x < size.Width && i.m_gridPos.y < size.Height)
            ? bytes
            : BoatSlots.Layout(items, new[] { size })[0];
        ModLog.Verbose($"StoolWindowServer.Fit: {items.Count} stacks, returns {fitted.Length} bytes");
        return fitted;
    }

    private static bool Parses(byte[] items)
    {
        bool ok = items != null;
        if (ok)
        {
            try
            {
                BoatSlots.Read(items);
            }
            catch (Exception e)
            {
                ok = false;
                ModLog.Warn($"StoolWindowServer.Parses: the items do not load ({e.GetType().Name}: {e.Message})");
            }
        }

        ModLog.Verbose($"StoolWindowServer.Parses: returns {ok}");
        return ok;
    }

    /// A player uses the boat chest right now and the chest is the one it shows.
    internal static bool Busy(ZDO ship, int slot)
    {
        int shown = ship.GetInt(BoatSlots.ShownHash);
        bool busy = ship.GetInt(ZDOVars.s_inUse) == 1 && (slot == shown || shown == LockBook.MastView);
        ModLog.Verbose($"StoolWindowServer.Busy: ship {ship.m_uid}, slot {slot}, returns {busy}");
        return busy;
    }

    private static bool Near(long peer, ZDO ship)
    {
        ZDO player = VanillaChestViews.PlayerZdo(peer);
        bool near = Pretended.Contains(peer) ||
                    (player != null && Vector3.Distance(player.GetPosition(), ship.GetPosition()) <= MaxDistance);
        ModLog.Verbose($"StoolWindowServer.Near: peer {peer}, returns {near}");
        return near;
    }

    private static void OnOpen(long sender, ZPackage package)
    {
        ZDOID ship = package.ReadZDOID();
        int view = package.ReadInt();
        WindowOpening result = Open(sender, ship, view);
        var reply = new ZPackage();
        reply.Write(ship);
        reply.Write(result.Ok);
        reply.Write(result.Reason);
        reply.Write(result.View);
        reply.Write(result.Skipped);
        reply.Write(result.Sections.Count);
        foreach (WindowSection section in result.Sections)
        {
            reply.Write(section.Slot);
            reply.Write(section.Width);
            reply.Write(section.Height);
            reply.Write(section.Items);
        }

        KyRpc.ToPeer(sender, OpenedMessage, reply);
        ModLog.Verbose($"StoolWindowServer.OnOpen: sender {sender}, answered {result.Describe()}");
    }

    private static void OnSave(long sender, ZPackage package)
    {
        ZDOID ship = package.ReadZDOID();
        int slot = package.ReadInt();
        byte[] items = package.ReadByteArray();
        bool saved = Save(sender, ship, slot, items);
        ModLog.Verbose($"StoolWindowServer.OnSave: sender {sender}, slot {slot}, returns {saved}");
    }

    private static void OnClose(long sender, ZPackage package)
    {
        Close(sender, package.ReadZDOID());
        ModLog.Verbose($"StoolWindowServer.OnClose: sender {sender}");
    }
}

/// <summary>The server's answer to a request to open a window.</summary>
internal sealed class WindowOpening
{
    private WindowOpening(bool ok, string reason, int view, List<WindowSection> sections, int skipped)
    {
        Ok = ok;
        Reason = reason;
        View = view;
        Sections = sections;
        Skipped = skipped;
        ModLog.Every("WindowOpening.ctor", 1f, $"ok {ok}, view {view}, returns {sections.Count} sections");
    }

    internal bool Ok { get; }
    internal string Reason { get; }
    internal int View { get; }
    internal List<WindowSection> Sections { get; }

    /// Chests the player asked for that another player holds or uses (not in the window).
    internal int Skipped { get; }

    internal static WindowOpening Refused(string reason)
    {
        var refused = new WindowOpening(false, reason, 0, new List<WindowSection>(), 0);
        ModLog.Verbose($"WindowOpening.Refused: returns {refused.Describe()}");
        return refused;
    }

    internal static WindowOpening Shown(int view, List<WindowSection> sections, int skipped)
    {
        var shown = new WindowOpening(true, string.Empty, view, sections, skipped);
        ModLog.Verbose($"WindowOpening.Shown: returns {shown.Describe()}");
        return shown;
    }

    internal string Describe()
    {
        string slots = string.Join(",", Sections.Select(s => s.Slot));
        string text = Ok
            ? $"shown view {View}, {Sections.Count} sections (slots {slots}), {Skipped} skipped"
            : $"refused: {Reason}";
        ModLog.Every("WindowOpening.Describe", 1f, $"returns {text}");
        return text;
    }
}

/// <summary>One chest of an opened window: size and items.</summary>
internal readonly struct WindowSection
{
    internal WindowSection(int slot, int width, int height, byte[] items)
    {
        Slot = slot;
        Width = width;
        Height = height;
        Items = items;
        ModLog.Every("WindowSection.ctor", 1f, $"slot {slot}, returns {width}x{height}, {items.Length} bytes");
    }

    internal int Slot { get; }
    internal int Width { get; }
    internal int Height { get; }
    internal byte[] Items { get; }
}
