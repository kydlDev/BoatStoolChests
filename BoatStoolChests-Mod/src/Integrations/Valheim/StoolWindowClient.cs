// StoolWindowClient.cs - client side of the stool windows (D-027 stages B and C): Shift+E on a stool or the mast.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-027 / D-028. Shift+E on a stool asks the server for that stool's chest and shows it in a window that exists
///     only on this PC (<see cref="LocalChestWindow" />); Shift+E on the mast asks for every free chest of the boat and
///     shows them in one window, one block of rows per chest (<see cref="OverviewLayout" />). Every change of a block
///     is sent to the server at once; items the server changes behind the window (a crafting mod) arrive as an update
///     and are put into the open window. Chests another player holds are left out and the player is told how many.
///     Closing the window lets the server free the chests.
/// </summary>
internal static class StoolWindowClient
{
    private const float ReopenDelay = 0.25f;
    private static readonly Dictionary<int, byte[]> Known = new();
    private static List<int> _slots = new();
    private static OverviewLayout _layout;
    private static ZDOID _ship;
    private static int _view;

    /// The text of the last refusal from the server (empty when none).
    internal static string LastRefusal { get; private set; } = string.Empty;

    /// The number of windows the server has shown to this player.
    internal static int Shown { get; private set; }

    /// The number of saves sent to the server.
    internal static int Sent { get; private set; }

    /// The number of updates from the server put into the window.
    internal static int Updates { get; private set; }

    /// The slots shown in the open window, in window order.
    internal static IReadOnlyList<int> Slots => _slots;

    /// True while a stool window or the overview is open.
    internal static bool IsOpen { get; private set; }

    /// Registers the server's messages and listens to the window; called when the feature starts.
    internal static void Register()
    {
        bool opened = KyRpc.Register(StoolWindowServer.OpenedMessage, OnOpened);
        bool update = KyRpc.Register(StoolWindowServer.UpdateMessage, OnUpdate);
        LocalChestWindow.Changed -= OnChanged;
        LocalChestWindow.Changed += OnChanged;
        LocalChestWindow.Closed -= OnClosed;
        LocalChestWindow.Closed += OnClosed;
        ModLog.Verbose($"StoolWindowClient.Register: opened {opened}, update {update}");
    }

    /// The boat and the view (a stool's chest slot, -1 for the mast overview) a seat of a boat with stool chests stands
    /// for; false for every other chair.
    internal static bool SeatView(Chair chair, out ZDOID ship, out int view)
    {
        ship = ZDOID.None;
        view = 0;
        ZNetView boat = chair != null ? chair.GetComponentInParent<ZNetView>() : null;
        bool found = VanillaChestViews.Active && boat != null && BoatIdentity.IsSupportedBoat(boat);
        if (found && chair.m_name == BoatIdentity.StoolName)
        {
            int index = BoatIdentity.GetStools(boat.gameObject).IndexOf(chair);
            found = index >= 0;
            view = index + 1;
        }
        else if (found)
        {
            view = LockBook.MastView;
        }

        if (found)
        {
            ship = boat.GetZDO().m_uid;
        }

        ModLog.Verbose($"StoolWindowClient.SeatView: chair {(chair != null ? chair.name : "none")}, returns {found}, " +
                       $"view {view}");
        return found;
    }

    /// True for a seat of a boat with stool chests (no stool order lookup: the hover text asks every frame); mast says
    /// whether it is the mast seat.
    internal static bool IsBoatSeat(Chair chair, out bool mast)
    {
        ZNetView boat = chair != null ? chair.GetComponentInParent<ZNetView>() : null;
        bool seat = VanillaChestViews.Active && boat != null && BoatIdentity.IsSupportedBoat(boat);
        mast = seat && chair.m_name != BoatIdentity.StoolName;
        ModLog.Every("StoolWindowClient.IsBoatSeat", 5f, $"returns {seat}, mast {mast}");
        return seat;
    }

    /// Shift+E on a chair: opens the window when it is a seat of a boat with stool chests. True when the press was used
    /// (the player must not sit down).
    internal static bool TryStart(Chair chair, bool hold)
    {
        bool used = SeatView(chair, out ZDOID ship, out int view);
        if (used && !hold)
        {
            Request(ship, view);
        }

        ModLog.Verbose($"StoolWindowClient.TryStart: chair {(chair != null ? chair.name : "none")}, hold {hold}, " +
                       $"returns {used}");
        return used;
    }

    /// Asks the server to open the view; a window that is open is closed first (its chests are freed in order).
    internal static void Request(ZDOID ship, int view)
    {
        bool replacing = LocalChestWindow.Chest != null;
        LocalChestWindow.Close();
        LastRefusal = string.Empty;
        if (replacing && ZNet.instance != null)
        {
            // the old window object is destroyed at the end of the frame; the new one needs a frame of its own
            ZNet.instance.StartCoroutine(RequestLater(ship, view));
        }
        else
        {
            SendOpen(ship, view);
        }

        ModLog.Verbose($"StoolWindowClient.Request: ship {ship}, view {view}, replacing a window {replacing}");
    }

    private static IEnumerator RequestLater(ZDOID ship, int view)
    {
        ModLog.Verbose($"StoolWindowClient.RequestLater: waits {ReopenDelay} s for ship {ship}, returns pending");
        yield return new WaitForSeconds(ReopenDelay);
        SendOpen(ship, view);
    }

    private static void SendOpen(ZDOID ship, int view)
    {
        var package = new ZPackage();
        package.Write(ship);
        package.Write(view);
        bool sent = KyRpc.ToServer(StoolWindowServer.OpenMessage, package);
        ModLog.Verbose($"StoolWindowClient.SendOpen: ship {ship}, view {view}, returns {sent}");
    }

    private static void OnOpened(long sender, ZPackage package)
    {
        ZDOID ship = package.ReadZDOID();
        bool ok = package.ReadBool();
        string reason = package.ReadString();
        int view = package.ReadInt();
        int skipped = package.ReadInt();
        int count = package.ReadInt();
        var sections = new List<WindowSection>();
        for (int i = 0; i < count; i++)
        {
            int slot = package.ReadInt();
            int width = package.ReadInt();
            int height = package.ReadInt();
            sections.Add(new WindowSection(slot, width, height, package.ReadByteArray()));
        }

        if (ok)
        {
            Show(ship, view, sections, skipped);
        }
        else
        {
            LastRefusal = reason;
            Say(reason);
        }

        ModLog.Verbose(
            $"StoolWindowClient.OnOpened: ok {ok}, view {view}, {sections.Count} sections, {skipped} left out");
    }

    private static void Show(ZDOID ship, int view, List<WindowSection> sections, int skipped)
    {
        var rows = sections.Select(s => Math.Max(s.Height, RowsOf(BoatSlots.Read(s.Items)))).ToList();
        int width = OverviewLayout.WidthOf(sections.Select(s => s.Width));
        var layout = new OverviewLayout(rows, width);
        string name = view == LockBook.MastView ? "Boat inventory (all chests)" : $"Stool chest {sections[0].Slot}";
        Inventory combined = Combine(sections, layout);
        var package = new ZPackage();
        combined.Save(package);
        bool shown = LocalChestWindow.Open(name, width, layout.TotalRows, package.GetArray());
        if (shown)
        {
            _ship = ship;
            _view = view;
            _slots = sections.Select(s => s.Slot).ToList();
            _layout = layout;
            IsOpen = true;
            Shown++;
            Known.Clear();
            for (int i = 0; i < _slots.Count; i++)
            {
                Known[i] = SectionBytes(combined, i);
            }

            if (skipped > 0)
            {
                Say($"{skipped} chest{(skipped == 1 ? " is" : "s are")} in use by other players.");
            }
        }

        ModLog.Verbose($"StoolWindowClient.Show: view {view}, {sections.Count} sections, returns {shown}");
    }

    private static Inventory Combine(List<WindowSection> sections, OverviewLayout layout)
    {
        var inventory = new Inventory("BoatStoolChests.window", null, layout.Width, layout.TotalRows);
        for (int i = 0; i < sections.Count; i++)
        {
            foreach (ItemDrop.ItemData item in BoatSlots.Read(sections[i].Items))
            {
                ItemDrop.ItemData copy = item.Clone();
                inventory.AddItem(copy, new Vector2i(item.m_gridPos.x, item.m_gridPos.y + layout.Offset(i)));
            }
        }

        ModLog.Verbose($"StoolWindowClient.Combine: {sections.Count} sections, returns {layout.TotalRows} rows");
        return inventory;
    }

    /// The items of one block of the open window as a saved inventory of its own (local rows).
    private static byte[] SectionBytes(Inventory window, int index)
    {
        int offset = _layout.Offset(index);
        int rows = _layout.Rows(index);
        var part = new Inventory("BoatStoolChests.part", null, _layout.Width, rows);
        foreach (ItemDrop.ItemData item in window.GetAllItems().Where(i => i.m_gridPos.y >= offset &&
                                                                           i.m_gridPos.y < offset + rows)
                     .OrderBy(i => i.m_gridPos.y).ThenBy(i => i.m_gridPos.x))
        {
            part.AddItem(item.Clone(), new Vector2i(item.m_gridPos.x, item.m_gridPos.y - offset));
        }

        var package = new ZPackage();
        part.Save(package);
        ModLog.Verbose($"StoolWindowClient.SectionBytes: block {index}, returns {package.Size()} bytes");
        return package.GetArray();
    }

    /// The items of block index of the open window with their window row (test and status support).
    internal static List<ItemDrop.ItemData> BlockItems(int index)
    {
        var items = new List<ItemDrop.ItemData>();
        if (IsOpen && LocalChestWindow.Chest != null && index >= 0 && index < _slots.Count)
        {
            int offset = _layout.Offset(index);
            items.AddRange(LocalChestWindow.Chest.GetInventory().GetAllItems()
                .Where(i => i.m_gridPos.y >= offset && i.m_gridPos.y < offset + _layout.Rows(index)));
        }

        ModLog.Verbose($"StoolWindowClient.BlockItems: block {index}, returns {items.Count} stacks");
        return items;
    }

    /// The first free cell of block index (window coordinates); (-1, -1) when the block is full.
    internal static Vector2i FreeCell(int index)
    {
        Vector2i cell = new(-1, -1);
        if (IsOpen && LocalChestWindow.Chest != null && index >= 0 && index < _slots.Count)
        {
            Inventory window = LocalChestWindow.Chest.GetInventory();
            int offset = _layout.Offset(index);
            for (int y = offset; y < offset + _layout.Rows(index) && cell.x < 0; y++)
            {
                for (int x = 0; x < _layout.Width && cell.x < 0; x++)
                {
                    cell = window.GetItemAt(x, y) == null ? new Vector2i(x, y) : cell;
                }
            }
        }

        ModLog.Verbose($"StoolWindowClient.FreeCell: block {index}, returns {cell}");
        return cell;
    }

    private static int RowsOf(IEnumerable<ItemDrop.ItemData> items)
    {
        int rows = items.Select(i => i.m_gridPos.y + 1).DefaultIfEmpty(0).Max();
        ModLog.Verbose($"StoolWindowClient.RowsOf: returns {rows}");
        return rows;
    }

    private static void OnChanged(byte[] bytes)
    {
        if (IsOpen && LocalChestWindow.Chest != null)
        {
            Inventory window = LocalChestWindow.Chest.GetInventory();
            for (int i = 0; i < _slots.Count; i++)
            {
                byte[] now = SectionBytes(window, i);
                if (!now.SequenceEqual(Known[i]))
                {
                    Known[i] = now;
                    var package = new ZPackage();
                    package.Write(_ship);
                    package.Write(_slots[i]);
                    package.Write(now);
                    KyRpc.ToServer(StoolWindowServer.SaveMessage, package);
                    Sent++;
                }
            }
        }

        ModLog.Verbose($"StoolWindowClient.OnChanged: open {IsOpen}, {Sent} saves sent");
    }

    private static void OnUpdate(long sender, ZPackage package)
    {
        ZDOID ship = package.ReadZDOID();
        int slot = package.ReadInt();
        byte[] bytes = package.ReadByteArray();
        int index = _slots.IndexOf(slot);
        if (IsOpen && ship == _ship)
        {
            if (index < 0 || _layout.Outgrown(index, RowsOf(BoatSlots.Read(bytes))))
            {
                Request(_ship, _view);
            }
            else
            {
                Replace(index, bytes);
            }
        }

        ModLog.Verbose($"StoolWindowClient.OnUpdate: ship {ship}, slot {slot}, window block {index}");
    }

    /// Puts the server's items into one block of the open window without reporting them back.
    private static void Replace(int index, byte[] bytes)
    {
        Inventory window = LocalChestWindow.Chest.GetInventory();
        int offset = _layout.Offset(index);
        int rows = _layout.Rows(index);
        LocalChestWindow.Muted = true;
        try
        {
            foreach (ItemDrop.ItemData old in window.GetAllItems().Where(i => i.m_gridPos.y >= offset &&
                                                                              i.m_gridPos.y < offset + rows).ToList())
            {
                window.RemoveItem(old);
            }

            foreach (ItemDrop.ItemData item in BoatSlots.Read(bytes))
            {
                window.AddItem(item.Clone(), new Vector2i(item.m_gridPos.x, item.m_gridPos.y + offset));
            }
        }
        finally
        {
            LocalChestWindow.Muted = false;
        }

        Known[index] = SectionBytes(window, index);
        Updates++;
        ModLog.Verbose($"StoolWindowClient.Replace: block {index}, {Updates} updates");
    }

    private static void OnClosed()
    {
        if (IsOpen)
        {
            IsOpen = false;
            var package = new ZPackage();
            package.Write(_ship);
            KyRpc.ToServer(StoolWindowServer.CloseMessage, package);
            _slots = new List<int>();
        }

        ModLog.Verbose($"StoolWindowClient.OnClosed: window closed, returns {Slots.Count} slots forgotten");
    }

    private static void Say(string text)
    {
        if (Player.m_localPlayer != null)
        {
            Player.m_localPlayer.Message(MessageHud.MessageType.Center, text);
        }

        ModLog.Verbose($"StoolWindowClient.Say: {text}");
    }
}
