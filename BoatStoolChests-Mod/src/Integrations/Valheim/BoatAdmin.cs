// BoatAdmin.cs - the admin actions of the F6 page, sent to the server with KydlCore KyRpc (D-024, D-025).

using System.Collections.Generic;
using System.Linq;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-024 / D-025: the mod has no console commands; what an admin may do is a control on the F6 page. A control
///     sends a KydlCore KyRpc message to the server, the server checks that the sender is an admin (or the host) and
///     answers. Restore gives back only items a hidden chest lost (BoatLedger.Glitched; the shown chest may be changed
///     by windows and crafting mods), so items a player took into the inventory can never be duplicated; the page shows
///     the button only while the server reports such chests.
/// </summary>
internal static class BoatAdmin
{
    internal const string RestoreRpc = "BoatStoolChests_Restore";
    internal const string CheckRpc = "BoatStoolChests_Check";
    internal const string ResultRpc = "BoatStoolChests_AdminResult";
    internal const string CheckResultRpc = "BoatStoolChests_CheckResult";

    /// The last answer of the server, shown on the F6 page.
    internal static string LastResult { get; private set; } = string.Empty;

    /// Chests of the boat the admin is on that can be restored (-1 = not asked yet / not an admin).
    internal static int Restorable { get; private set; } = -1;

    /// Registers the messages with KydlCore (feature Start); true when all are known.
    internal static bool Register()
    {
        bool restore = KyRpc.Register(RestoreRpc, OnRestore);
        bool check = KyRpc.Register(CheckRpc, OnCheck);
        bool result = KyRpc.Register(ResultRpc, OnResult);
        bool checkResult = KyRpc.Register(CheckResultRpc, OnCheckResult);
        bool ok = restore && check && result && checkResult;
        ModLog.Verbose($"BoatAdmin.Register: returns {ok}");
        return ok;
    }

    /// Client: asks the server to restore the boat the local player is on.
    internal static bool SendRestore()
    {
        bool sent = SendForLocalShip(RestoreRpc);
        LastResult = sent ? "Restore asked, waiting for the server" : "Stand on a boat first";
        ModLog.Verbose($"BoatAdmin.SendRestore: returns {sent}");
        return sent;
    }

    /// Client: asks the server how many chests of the local player's boat can be restored (the page, every 2 s).
    internal static bool SendCheck()
    {
        bool sent = SendForLocalShip(CheckRpc);
        if (!sent)
        {
            Restorable = -1;
        }

        ModLog.Every("BoatAdmin.SendCheck", 5f, $"BoatAdmin.SendCheck: returns {sent}, restorable {Restorable}");
        return sent;
    }

    private static bool SendForLocalShip(string rpc)
    {
        var ship = Ship.GetLocalShip();
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        bool sent = false;
        if (zdo != null)
        {
            var package = new ZPackage();
            package.Write(zdo.m_uid);
            sent = KyRpc.ToServer(rpc, package);
        }

        ModLog.Every($"BoatAdmin.SendForLocalShip.{rpc}", 5f, $"BoatAdmin.SendForLocalShip: {rpc}, returns {sent}");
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

        ModLog.Every($"BoatAdmin.IsAdmin.{sender}", 5f, $"BoatAdmin.IsAdmin: sender {sender}, returns {admin}");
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

        var answer = new ZPackage();
        answer.Write(result);
        KyRpc.ToPeer(sender, ResultRpc, answer);
        ModLog.Verbose($"BoatAdmin.OnRestore: sender {sender}, {result}");
    }

    private static void OnCheck(long sender, ZPackage package)
    {
        int count = -1;
        if (KyRpc.IsServer && IsAdmin(sender))
        {
            ZDO ship = ZDOMan.instance.GetZDO(package.ReadZDOID());
            if (ship != null && VanillaChestViews.LayoutOf(ship) != null)
            {
                BoatLedger.Track(ship);
                count = BoatLedger.Glitched(ship).Count;
            }
        }

        var answer = new ZPackage();
        answer.Write(count);
        KyRpc.ToPeer(sender, CheckResultRpc, answer);
        ModLog.Every($"BoatAdmin.OnCheck.{sender}", 5f, $"BoatAdmin.OnCheck: sender {sender}, restorable {count}");
    }

    private static void OnResult(long sender, ZPackage package)
    {
        LastResult = package.ReadString();
        if (Player.m_localPlayer != null)
        {
            Player.m_localPlayer.Message(MessageHud.MessageType.TopLeft, LastResult);
        }

        ModLog.Verbose($"BoatAdmin.OnResult: from {sender}, {LastResult}");
    }

    private static void OnCheckResult(long sender, ZPackage package)
    {
        Restorable = package.ReadInt();
        ModLog.Every("BoatAdmin.OnCheckResult", 5f, $"BoatAdmin.OnCheckResult: restorable {Restorable}");
    }

    /// Server: gives the glitched chests their journal content back (D-025); the answer for the admin.
    internal static string Restore(ZDO ship)
    {
        string result;
        ShipLayout layout = VanillaChestViews.LayoutOf(ship);
        if (layout == null)
        {
            result = "This boat has no stool chests";
        }
        else if (ship.GetInt(ZDOVars.s_inUse) == 1)
        {
            result = "Someone has the boat chest open, try again when it is closed";
        }
        else
        {
            BoatLedger.ConfirmShown(ship);
            List<(int Slot, List<ItemDrop.ItemData> Saved)> glitched = BoatLedger.Glitched(ship);
            if (glitched.Count > 0)
            {
                List<List<ItemDrop.ItemData>> slots = BoatSlots.ReadAll(ship, layout.Sizes);
                int before = slots.Sum(BoatSlots.Total);
                foreach ((int slot, List<ItemDrop.ItemData> saved) in glitched)
                {
                    slots[slot] = saved;
                }

                BoatSlots.WriteAll(ship, layout.Sizes, slots);
                result = $"Restored {glitched.Count} chests ({slots.Sum(BoatSlots.Total) - before} items came back)";
            }
            else
            {
                result = "Nothing to restore: every chest matches its last legitimate content";
            }
        }

        ModLog.Verbose($"BoatAdmin.Restore: ship {ship.m_uid}, returns {result}");
        return result;
    }
}
