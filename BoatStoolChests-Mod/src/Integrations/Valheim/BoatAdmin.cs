// BoatAdmin.cs - the admin actions of the F6 page, sent to the server with KydlCore KyRpc (D-024).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-024: the mod has no console commands; what an admin may do is a button on the F6 page. A button sends a
///     KydlCore KyRpc message to the server, the server checks that the sender is an admin (or the host) and answers
///     with a text the page shows. Actions: restore the empty chests of the boat the admin is on from the journal, and
///     write the journal now.
/// </summary>
internal static class BoatAdmin
{
    internal const string RestoreRpc = "BoatStoolChests_Restore";
    internal const string SnapshotRpc = "BoatStoolChests_Snapshot";
    internal const string ResultRpc = "BoatStoolChests_AdminResult";

    /// The last answer of the server, shown on the F6 page.
    internal static string LastResult { get; private set; } = string.Empty;

    /// Registers the three messages with KydlCore (feature Start); true when all are known.
    internal static bool Register()
    {
        bool ok = KyRpc.Register(RestoreRpc, OnRestore) & KyRpc.Register(SnapshotRpc, OnSnapshot) &
                  KyRpc.Register(ResultRpc, OnResult);
        ModLog.Verbose($"BoatAdmin.Register: returns {ok}");
        return ok;
    }

    /// Client: asks the server to restore the boat the local player is on.
    internal static bool SendRestore()
    {
        var ship = Ship.GetLocalShip();
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        bool sent = false;
        if (zdo != null)
        {
            var package = new ZPackage();
            package.Write(zdo.m_uid);
            sent = KyRpc.ToServer(RestoreRpc, package);
        }

        LastResult = sent ? "Restore asked, waiting for the server" : "Stand on a boat first";
        ModLog.Verbose($"BoatAdmin.SendRestore: ship {(zdo != null ? zdo.m_uid.ToString() : "none")}, returns {sent}");
        return sent;
    }

    /// Client: asks the server to write the journal now.
    internal static bool SendSnapshot()
    {
        bool sent = KyRpc.ToServer(SnapshotRpc, new ZPackage());
        LastResult = sent ? "Journal asked, waiting for the server" : "No server";
        ModLog.Verbose($"BoatAdmin.SendSnapshot: returns {sent}");
        return sent;
    }

    /// Server: true when the sender is an admin of this server or the host's own game.
    internal static bool IsAdmin(long sender)
    {
        bool admin;
        if (sender == ZDOMan.GetSessionID())
        {
            admin = ZNet.instance.LocalPlayerIsAdminOrHost();
        }
        else
        {
            ZNetPeer peer = ZNet.instance.GetPeer(sender);
            admin = peer != null && peer.m_socket != null && ZNet.instance.IsAdmin(peer.m_socket.GetHostName());
        }

        ModLog.Verbose($"BoatAdmin.IsAdmin: sender {sender}, returns {admin}");
        return admin;
    }

    private static void OnRestore(long sender, ZPackage package)
    {
        string result = "Only admins may restore chests";
        if (KyRpc.IsServer && IsAdmin(sender))
        {
            ZDO ship = ZDOMan.instance.GetZDO(package.ReadZDOID());
            result = ship != null ? Restore(ship) : "That boat is not known to the server";
        }

        Answer(sender, result);
        ModLog.Verbose($"BoatAdmin.OnRestore: sender {sender}, {result}");
    }

    private static void OnSnapshot(long sender, ZPackage package)
    {
        string result = "Only admins may write the journal";
        if (KyRpc.IsServer && IsAdmin(sender))
        {
            BoatVault.SnapshotSoon();
            result = "The journal is written within a few seconds";
        }

        Answer(sender, result);
        ModLog.Verbose($"BoatAdmin.OnSnapshot: sender {sender}, {result}");
    }

    private static void OnResult(long sender, ZPackage package)
    {
        LastResult = package.ReadString();
        if (Player.m_localPlayer != null)
        {
            Player.m_localPlayer.Message(MessageHud.MessageType.Center, LastResult);
        }

        ModLog.Verbose($"BoatAdmin.OnResult: from {sender}, {LastResult}");
    }

    private static void Answer(long sender, string text)
    {
        var package = new ZPackage();
        package.Write(text);
        bool sent = KyRpc.ToPeer(sender, ResultRpc, package);
        ModLog.Verbose($"BoatAdmin.Answer: to {sender}, sent {sent}, {text}");
    }

    /// Server: fills the boat's empty chests from the journal (RestoreRule); the answer for the admin.
    internal static string Restore(ZDO ship)
    {
        string result;
        ShipLayout layout = VanillaChestViews.LayoutOf(ship);
        string boatId = ship.GetString(BoatIdentity.BoatIdHash, string.Empty);
        if (layout == null || !ChestKey.IsValidBoatId(boatId))
        {
            result = "This boat has no stool chests";
        }
        else if (ship.GetInt(ZDOVars.s_inUse) == 1)
        {
            result = "Someone has the boat chest open, try again when it is closed";
        }
        else
        {
            var journal = JournalFile.Load().ToDictionary(c => c.Key);
            List<List<ItemDrop.ItemData>> slots = BoatSlots.ReadAll(ship, layout.Sizes);
            var saved = new List<List<ItemDrop.ItemData>>();
            for (int s = 0; s < slots.Count; s++)
            {
                saved.Add(journal.TryGetValue(ChestKey.Format(boatId, s), out JournalChest row)
                    ? BoatSlots.Read(row.Items)
                    : new List<ItemDrop.ItemData>());
            }

            bool[] fill = RestoreRule.Slots(slots.Select(BoatSlots.Total).ToArray(),
                saved.Select(BoatSlots.Total).ToArray());
            for (int s = 0; s < slots.Count; s++)
            {
                slots[s] = fill[s] ? saved[s] : slots[s];
            }

            int count = fill.Count(f => f);

            int restoredItems = Enumerable.Range(0, fill.Length).Where(s => fill[s])
                .Sum(s => BoatSlots.Total(saved[s]));
            if (count > 0)
            {
                BoatSlots.WriteAll(ship, layout.Sizes, slots);
            }

            result = count > 0
                ? $"Restored {count} empty chests ({restoredItems} items)"
                : "Nothing to restore: every chest with journal items still holds items";
        }

        ModLog.Verbose($"BoatAdmin.Restore: ship {ship.m_uid}, returns {result}");
        return result;
    }
}
