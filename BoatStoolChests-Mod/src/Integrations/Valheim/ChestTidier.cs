// ChestTidier.cs - server: a chest nobody has open any more is tidied (D-010).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-010, D-031. When a chest is closed (a stool window, or the boat chest of a player without the mod) its partial
///     stacks are merged and the items move to the top left. Only that chest changes: chests stay separate. Never while
///     someone holds it, while the mast view is shown, or while a chest of the boat still waits for a restore.
/// </summary>
internal static class ChestTidier
{
    private static readonly HashSet<ZDOID> OpenShips = new();

    /// A new world: ship ids of the old session are meaningless.
    internal static void ResetForWorld()
    {
        int forgotten = OpenShips.Count;
        OpenShips.Clear();
        ModLog.Verbose($"ChestTidier.ResetForWorld: {forgotten} open boat chests forgotten");
    }

    /// Twice a second per watched ship: the boat chest was open and is closed now, so what it shows is tidied.
    internal static void Watch(ZDO ship)
    {
        if (ship.GetInt(ZDOVars.s_inUse) == 1)
        {
            OpenShips.Add(ship.m_uid);
        }
        else if (OpenShips.Remove(ship.m_uid))
        {
            int shown = ship.GetInt(BoatSlots.ShownHash);
            ShipLayout layout = VanillaChestViews.LayoutOf(ship);
            if (layout != null && shown != LockBook.MastView && !StoolWindowServer.HasOverview(ship.m_uid) &&
                StoolWindowServer.Locks.HolderOf(ship.m_uid.ToString(), shown) == LockBook.NoHolder)
            {
                Tidy(ship, layout, shown);
            }
        }

        ModLog.Every("ChestTidier.Watch", 5d, $"ChestTidier.Watch: {OpenShips.Count} boat chests open");
    }

    /// Tidies one chest of the ship; true when its cells were rewritten (the item total stays the same).
    internal static bool Tidy(ZDO ship, ShipLayout layout, int slot)
    {
        bool rewritten = false;
        int shown = ship.GetInt(BoatSlots.ShownHash);
        if (slot >= 0 && slot < layout.Sizes.Count && shown != LockBook.MastView &&
            !VanillaChestViews.Blocked(ship, slot))
        {
            int key = slot == shown ? ZDOVars.s_items : BoatSlots.SlotHash(slot);
            SlotSize size = slot == shown ? layout.Sizes[0] : layout.Sizes[slot];
            List<ItemDrop.ItemData> items = BoatSlots.Read(ship.GetByteArray(key));
            byte[] tidy = BoatSlots.Layout(items, new[] { size })[0];
            List<ItemDrop.ItemData> result = BoatSlots.Read(tidy);
            if (!SameCells(items, result) && BoatSlots.Total(items) == BoatSlots.Total(result))
            {
                ship.SetOwner(ZDOMan.GetSessionID());
                ship.Set(key, tidy);
                if (slot == shown)
                {
                    BoatLedger.ConfirmShown(ship);
                }
                else
                {
                    BoatLedger.Confirm(ship, new[] { slot });
                }

                rewritten = true;
                ModLog.State("chest tidied", $"{items.Count} stacks", $"{result.Count} stacks",
                    $"ship {ship.m_uid}, slot {slot}");
            }
        }

        ModLog.Verbose($"ChestTidier.Tidy: ship {ship.m_uid}, slot {slot}, shown {shown}, returns {rewritten}");
        return rewritten;
    }

    private static bool SameCells(List<ItemDrop.ItemData> before, List<ItemDrop.ItemData> after)
    {
        bool same = before.Count == after.Count && before.Zip(after,
                (a, b) => a.m_gridPos.x == b.m_gridPos.x && a.m_gridPos.y == b.m_gridPos.y && a.m_stack == b.m_stack)
            .All(equal => equal);
        ModLog.Verbose($"ChestTidier.SameCells: {before.Count} and {after.Count} stacks, returns {same}");
        return same;
    }
}
