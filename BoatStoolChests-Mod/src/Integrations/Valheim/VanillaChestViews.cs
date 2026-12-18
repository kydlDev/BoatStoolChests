// VanillaChestViews.cs - server side of idea S1: the boat chest shows the chest of the stool the opener sits on.

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Configuration;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     Idea S1 (D-022), server only, works for players without the mod and console players. Every request to open a
///     boat chest passes the server. When the opener sits on a stool (or at the mast) the server swaps that view into
///     the boat chest before it lets the player open it: it takes the ship ZDO, keeps the shown items in their own key,
///     writes the wanted view into ZDOVars.s_items, then grants the opening the way the game does. Nothing is swapped
///     back on close: the key <see cref="BoatSlots.ShownHash" /> always says what the boat chest holds.
/// </summary>
internal static class VanillaChestViews
{
    private const float GrantDelay = 1.2f;
    private static readonly int RequestOpenHash = "RPC_RequestOpen".GetStableHashCode();
    private static readonly Dictionary<long, int> Forced = new();
    private static readonly Dictionary<int, ShipLayout> Layouts = new();
    private static readonly Dictionary<long, SeatMemory> Remembered = new();
    private static long _handledMsg;

    /// Set while the stool chests feature runs.
    internal static bool Active { get; set; }

    /// Test hook support: the next opens of this player get this view (0 boat, k + 1 stool k, -1 mast).
    internal static void Force(long peer, int view)
    {
        Forced[peer] = view;
        ModLog.Verbose($"VanillaChestViews.Force: peer {peer} gets view {view}");
    }

    /// Test hook support: forget every forced view.
    internal static void ClearForced()
    {
        int count = Forced.Count;
        Forced.Clear();
        ModLog.Verbose($"VanillaChestViews.ClearForced: {count} forced views removed");
    }

    /// A new world (or relog): remembered seats hold ship ids of the old session; forget them.
    internal static void ResetForWorld()
    {
        int forgotten = Remembered.Count;
        Remembered.Clear();
        StoolWindowServer.ResetForWorld();
        _handledMsg = 0;
        ModLog.Verbose($"VanillaChestViews.ResetForWorld: {forgotten} remembered seats forgotten");
    }

    /// True when the routed RPC was an open request of a boat chest that the server answered itself (skip vanilla).
    internal static bool Intercept(ZRoutedRpc.RoutedRPCData data)
    {
        bool handled = false;
        if (data.m_msgID == _handledMsg && _handledMsg != 0)
        {
            handled = true;
        }
        else if (Active && data.m_methodHash == RequestOpenHash && !data.m_targetZDO.IsNone() &&
                 ZNet.instance != null &&
                 ZNet.instance.IsServer())
        {
            handled = TryOpen(data.m_senderPeerID, data.m_targetZDO);
            if (handled)
            {
                _handledMsg = data.m_msgID;
            }
        }

        if (handled)
        {
            ModLog.Verbose($"VanillaChestViews.Intercept: msg {data.m_msgID}, returns {handled}");
        }

        return handled;
    }

    /// Swaps the opener's view into the boat chest and grants the opening; false leaves the request to the game.
    private static bool TryOpen(long sender, ZDOID target)
    {
        bool granted = false;
        ZDO ship = ZDOMan.instance.GetZDO(target);
        ShipLayout layout = ship != null ? LayoutOf(ship) : null;
        if (layout != null && ship.GetInt(ZDOVars.s_inUse) != 1)
        {
            BoatLedger.Track(ship);
            int view = ViewFor(sender, ship, layout);
            int shown = ship.GetInt(BoatSlots.ShownHash);
            if (StoolWindowServer.Locks.Blocks(ship.m_uid.ToString(), view, sender))
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(sender, ship.m_uid, "RPC_OpenResponse", false);
                ModLog.Warn(
                    $"VanillaChestViews.TryOpen: view {view} of ship {ship.m_uid} is held by a player's window");
                granted = true;
            }
            else if (Blocked(ship, view))
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(sender, ship.m_uid, "RPC_OpenResponse", false);
                ModLog.Warn($"VanillaChestViews.TryOpen: ship {ship.m_uid} has a hidden chest that lost items, " +
                            "that view stays closed until an admin restores it (F6)");
                granted = true;
            }
            else if (view != shown && Swap(ship, layout, shown, view))
            {
                ship.SetOwner(sender);
                ZDOMan.instance.ForceSendZDO(sender, ship.m_uid);
                ZNet.instance.StartCoroutine(GrantLater(sender, ship.m_uid));
                granted = true;
            }
        }

        ModLog.Verbose($"VanillaChestViews.TryOpen: sender {sender}, ship {target}, returns {granted}");
        return granted;
    }

    /// Grants the opening after every client loaded the swapped items (containers reload once a second); a player who
    /// opened the old items could save them back over the new view.
    private static IEnumerator GrantLater(long sender, ZDOID ship)
    {
        yield return new WaitForSeconds(GrantDelay);
        ZDO zdo = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(ship) : null;
        bool free = zdo != null && zdo.GetInt(ZDOVars.s_inUse) != 1;
        if (free)
        {
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, ship, "RPC_OpenResponse", true);
        }

        ModLog.Verbose($"VanillaChestViews.GrantLater: sender {sender}, ship {ship}, granted {free}");
    }

    /// True when the wanted view would show a hidden chest that lost items (the mast overview shows them all): opening
    /// it would make the loss legitimate (D-025). The shown view is recorded first.
    internal static bool Blocked(ZDO ship, int view)
    {
        BoatLedger.ConfirmShown(ship);
        List<(int Slot, List<ItemDrop.ItemData> Saved)> glitched = BoatLedger.Glitched(ship);
        bool blocked = glitched.Count > 0 && (view == BoatSlots.ShowsMast || glitched.Any(g => g.Slot == view));
        ModLog.Verbose($"VanillaChestViews.Blocked: view {view}, {glitched.Count} glitched, returns {blocked}");
        return blocked;
    }

    /// The view the sender should see: forced by a test, else the seat now, else the seat left less than a minute ago.
    private static int ViewFor(long sender, ZDO ship, ShipLayout layout)
    {
        int view;
        if (Forced.TryGetValue(sender, out int forced))
        {
            view = forced;
        }
        else
        {
            int seated = SeatView(PlayerZdo(sender), ship, layout);
            bool known = Remembered.TryGetValue(sender, out SeatMemory memory) && memory.Ship == ship.m_uid;
            view = ViewChoice.Pick(seated, known ? memory.View : ViewChoice.NoView,
                known ? Time.time - memory.Time : -1f);
            Remembered.Remove(sender);
        }

        ModLog.Verbose($"VanillaChestViews.ViewFor: sender {sender}, returns view {view}");
        return view;
    }

    /// The seat view (k + 1 stool k, -1 mast) of the player on this ship; ViewChoice.NoView when not seated on it.
    internal static int SeatView(ZDO player, ZDO ship, ShipLayout layout)
    {
        int view = ViewChoice.NoView;
        if (player != null && ship != null && layout != null && layout.SitHashes.Any(h => player.GetInt(h) == 1) &&
            player.GetConnectionZDOID(ZDOExtraData.ConnectionType.SyncTransform) == ship.m_uid)
        {
            Vector3 at = player.GetVec3(ZDOVars.s_relPosHash, Vector3.zero);
            int seat = SeatRules.Pick(new Point(at.x, at.y, at.z), layout.Stools, layout.Masts);
            if (seat != SeatRules.None)
            {
                view = seat == SeatRules.Mast ? BoatSlots.ShowsMast : seat + 1;
            }
        }

        ModLog.Verbose($"VanillaChestViews.SeatView: returns {view}");
        return view;
    }

    /// SeatWatcher saw the player on a seat of the ship (refreshed while seated, so the age counts from standing up).
    internal static void RememberSeat(long peer, ZDOID ship, int view)
    {
        Remembered[peer] = new SeatMemory(ship, view, Time.time);
        ModLog.Verbose($"VanillaChestViews.RememberSeat: peer {peer}, ship {ship}, view {view}");
    }

    internal static ZDO PlayerZdo(long sender)
    {
        ZDO zdo = null;
        if (sender == ZDOMan.GetSessionID() && Player.m_localPlayer != null)
        {
            zdo = Player.m_localPlayer.GetComponent<ZNetView>()?.GetZDO();
        }
        else
        {
            ZNetPeer peer = ZNet.instance.GetPeer(sender);
            zdo = peer != null ? ZDOMan.instance.GetZDO(peer.m_characterID) : null;
        }

        ModLog.Verbose(
            $"VanillaChestViews.PlayerZdo: sender {sender}, returns {(zdo != null ? zdo.m_uid.ToString() : "none")}");
        return zdo;
    }

    /// Writes the wanted view into the boat chest; false (nothing written) when the item totals would not match.
    internal static bool Swap(ZDO ship, ShipLayout layout, int shown, int view)
    {
        List<List<ItemDrop.ItemData>> slots = BoatSlots.ReadAll(ship, layout.Sizes);

        int before = BoatSlots.Total(slots.SelectMany(s => s));
        SlotSize[] viewSize = new[] { new SlotSize(layout.Sizes[0].Width, layout.Sizes[0].Height) };
        List<ItemDrop.ItemData> wanted = view == BoatSlots.ShowsMast ? slots.SelectMany(s => s).ToList() : slots[view];
        byte[] shownBytes = BoatSlots.Layout(wanted, viewSize)[0];
        byte[][] stored = new byte[layout.Sizes.Count][];
        for (int s = 0; s < layout.Sizes.Count; s++)
        {
            bool inView = view == BoatSlots.ShowsMast || view == s;
            stored[s] =
                BoatSlots.Layout(inView ? new List<ItemDrop.ItemData>() : slots[s], new[] { layout.Sizes[s] })[0];
        }

        int after = BoatSlots.Total(BoatSlots.Read(shownBytes)) +
                    stored.Sum(b => BoatSlots.Total(BoatSlots.Read(b)));
        bool ok = before == after;
        if (ok)
        {
            ship.SetOwner(ZDOMan.GetSessionID());
            for (int s = 0; s < stored.Length; s++)
            {
                ship.Set(BoatSlots.SlotHash(s), stored[s]);
            }

            ship.Set(ZDOVars.s_items, shownBytes);
            ship.Set(BoatSlots.ShownHash, view);
            ModLog.State("boat chest view", shown.ToString(), view.ToString(), $"ship {ship.m_uid}, {after} items");
        }
        else
        {
            ModLog.Warn($"VanillaChestViews.Swap: totals differ ({before} before, {after} after), nothing written");
        }

        ModLog.Verbose($"VanillaChestViews.Swap: ship {ship.m_uid}, {shown} to {view}, returns {ok}");
        return ok;
    }

    /// Forgets the layouts read so far: the next LayoutOf reads them again (a setting that decides sizes changed).
    internal static void ResetLayouts()
    {
        int forgotten = Layouts.Count;
        Layouts.Clear();
        ModLog.Verbose($"VanillaChestViews.ResetLayouts: {forgotten} layout(s) forgotten");
    }

    /// Sizes and seats of the ship's prefab; null for ships without stool chests.
    internal static ShipLayout LayoutOf(ZDO ship)
    {
        int prefabHash = ship.GetPrefab();
        if (!Layouts.TryGetValue(prefabHash, out ShipLayout layout))
        {
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefabHash) : null;
            layout = prefab != null && BoatIdentity.SupportedBoatNames.Contains(prefab.name)
                ? ShipLayout.From(prefab, BoatSizeSync.Apply(prefabHash, StoolChestSize.ReadBoatChest(prefab)),
                    StoolChestSize.ReadBoatChest(prefab))
                : null;
            Layouts[prefabHash] = layout;
        }

        // a mod may enlarge the chest of the boat in the world only: the built chest wins over the prefab
        ZNetView live = layout != null && ZNetScene.instance != null ? ZNetScene.instance.FindInstance(ship) : null;
        if (live != null)
        {
            Vector2i seen = StoolChestSize.ReadBoatChest(live.gameObject);
            BoatSizeSync.Report(prefabHash, seen);
            Vector2i size = BoatSizeSync.Apply(prefabHash, seen);
            if (size.x > 0 && (size.x != layout.Sizes[0].Width || size.y != layout.Sizes[0].Height))
            {
                GameObject own = ZNetScene.instance.GetPrefab(prefabHash);
                layout = ShipLayout.From(own, size, StoolChestSize.ReadBoatChest(own));
                Layouts[prefabHash] = layout;
                ModLog.State("boat chest size", "prefab", $"{size.x}x{size.y}", $"ship {ship.m_uid}");
            }
        }

        ModLog.Verbose(
            $"VanillaChestViews.LayoutOf: prefab {prefabHash}, returns {(layout != null ? "layout" : "none")}");
        return layout;
    }
}

/// <summary>
///     What the server needs to know about a boat prefab: chest sizes (slot 0 boat, k + 1 stool k) and seats.
/// </summary>
internal sealed class ShipLayout
{
    private ShipLayout(List<SlotSize> sizes, List<Point> stools, List<Point> masts, List<int> sitHashes)
    {
        Sizes = sizes;
        Stools = stools;
        Masts = masts;
        SitHashes = sitHashes;
        ModLog.Verbose($"ShipLayout: {sizes.Count} slots, {stools.Count} stools, {masts.Count} masts");
    }

    internal List<SlotSize> Sizes { get; }
    internal List<Point> Stools { get; }
    internal List<Point> Masts { get; }

    /// ZDO keys of the sitting animations of the ship's chairs (ZSyncAnimation: 438569 + hash, 1 while seated): a
    /// player standing next to a stool has the same position on the ship but not this flag.
    internal List<int> SitHashes { get; }

    /// Reads the layout from the boat prefab: the boat chest as it is now, the stool chests the size of it (or of the
    /// prefab's own chest, the smallest size of the boat, while [General] Stool Chest Size Follows Boat Chest is off).
    internal static ShipLayout From(GameObject prefab, Vector2i boat, Vector2i prefabChest)
    {
        List<Chair> stools = BoatIdentity.GetStools(prefab);
        var sizes = new List<SlotSize> { new(boat.x, boat.y) };
        bool follow = ModSettings.StoolSizeFollowsBoat;
        sizes.AddRange(stools.Select(_ => new SlotSize(ChestSize.Width(boat.x, prefabChest.x, follow),
            ChestSize.Height(boat.y, prefabChest.y, follow))));
        Transform root = prefab.transform;
        var stoolSeats = stools.Select(c => Seat(root, c)).ToList();
        var masts = prefab.GetComponentsInChildren<Chair>(true).Where(c => c.m_name != BoatIdentity.StoolName)
            .Select(c => Seat(root, c)).ToList();
        var sit = prefab.GetComponentsInChildren<Chair>(true)
            .Select(c => 438569 + Animator.StringToHash(c.m_attachAnimation)).Distinct().ToList();
        var layout = new ShipLayout(sizes, stoolSeats, masts, sit);
        ModLog.Verbose($"ShipLayout.From: {prefab.name}, boat chest {boat}, returns layout");
        return layout;
    }

    private static Point Seat(Transform root, Chair chair)
    {
        Transform at = chair.m_attachPoint != null ? chair.m_attachPoint : chair.transform;
        Vector3 local = root.InverseTransformPoint(at.position);
        var point = new Point(local.x, local.y, local.z);
        ModLog.Verbose($"ShipLayout.Seat: {chair.name}, returns {point}");
        return point;
    }
}

/// <summary>The last seat a player was seen on: ship, view and time (D-023).</summary>
internal readonly struct SeatMemory
{
    internal SeatMemory(ZDOID ship, int view, float time)
    {
        Ship = ship;
        View = view;
        Time = time;
        ModLog.Verbose($"SeatMemory: ship {ship}, view {view}, time {time}");
    }

    internal ZDOID Ship { get; }
    internal int View { get; }
    internal float Time { get; }
}
