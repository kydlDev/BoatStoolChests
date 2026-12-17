// ChestsPage.cs - the F6 "Chests" page: the chests of the boat you are on, and the admin buttons (D-024).

using System.Collections.Generic;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;

namespace BoatStoolChests.Presentation.Hub.ViewModels;

/// <summary>
///     What the KY hub (F6) shows on the Chests page (KydlCore draws it, rebuilt every 2 s): the boat the player is on,
///     what its boat chest shows right now and how full every chest is. Server admins (and the host) also get the
///     buttons for every action of the mod: restore the empty chests from the journal and write the journal now.
/// </summary>
internal static class ChestsPage
{
    /// Builds the page from the live game state; never null, also while no world is loaded.
    internal static KyPage Build()
    {
        var page = new KyPage();
        KySection boat = page.Section(Loc.T("boatstoolchests_page_boat"));
        var ship = Ship.GetLocalShip();
        ZDO zdo = ship != null ? ship.GetComponent<ZNetView>()?.GetZDO() : null;
        ShipLayout layout = zdo != null ? VanillaChestViews.LayoutOf(zdo) : null;
        var state = new List<string>();
        if (layout == null)
        {
            boat.Note(Loc.T("boatstoolchests_page_noboat"));
        }
        else
        {
            Fill(boat, ship, zdo, layout, state);
        }

        Admin(page.Section(Loc.T("boatstoolchests_page_admin")), layout != null);
        page.State = string.Join("|", state) + "|" + BoatAdmin.LastResult + "|" + BoatAdmin.Restorable;
        ModLog.Verbose($"ChestsPage.Build: ship {(zdo != null ? zdo.m_uid.ToString() : "none")}, returns page");
        return page;
    }

    /// The boat the player is on: what its chest shows and how full every chest is.
    private static void Fill(KySection boat, Ship ship, ZDO zdo, ShipLayout layout, List<string> state)
    {
        int shown = zdo.GetInt(BoatSlots.ShownHash);
        boat.Value(Loc.T("boatstoolchests_page_type"), Utils.GetPrefabName(ship.gameObject));
        boat.Value(Loc.T("boatstoolchests_page_shown"), SlotName(shown));
        List<List<ItemDrop.ItemData>> slots = BoatSlots.ReadAll(zdo, layout.Sizes);
        for (int s = 0; s < slots.Count; s++)
        {
            string fill = $"{slots[s].Count} / {layout.Sizes[s].Cells} " + Loc.T("boatstoolchests_page_slots") +
                          $", {BoatSlots.Total(slots[s])} " + Loc.T("boatstoolchests_page_items");
            boat.Value(SlotName(s), fill);
            state.Add(fill);
        }

        state.Add(shown.ToString());
        ModLog.Verbose($"ChestsPage.Fill: {slots.Count} chests, shown {shown}");
    }

    /// The admin buttons, for the host and server admins only.
    private static void Admin(KySection admin, bool onBoat)
    {
        bool isAdmin = ZNet.instance != null && ZNet.instance.LocalPlayerIsAdminOrHost();
        if (!isAdmin)
        {
            admin.Note(Loc.T("boatstoolchests_page_admin_only"));
        }
        else if (!onBoat)
        {
            admin.Note(Loc.T("boatstoolchests_page_admin_noboat"));
        }
        else
        {
            BoatAdmin.SendCheck();
            if (BoatAdmin.Restorable > 0)
            {
                admin.Button(Loc.T("boatstoolchests_page_restore"), () => BoatAdmin.SendRestore());
                admin.Note(Loc.T("boatstoolchests_page_restore_note"));
            }
            else
            {
                admin.Note(Loc.T("boatstoolchests_page_nothing"));
            }

            if (BoatAdmin.LastResult.Length > 0)
            {
                admin.Value(Loc.T("boatstoolchests_page_last"), BoatAdmin.LastResult);
            }
        }

        ModLog.Verbose($"ChestsPage.Admin: admin {isAdmin}, on boat {onBoat}");
    }

    /// "Boat chest", "Stool 1" (stool index 0), "Mast overview".
    internal static string SlotName(int slot)
    {
        string name = slot switch
        {
            BoatSlots.ShowsMast => Loc.T("boatstoolchests_page_mast"),
            BoatSlots.ShowsBoat => Loc.T("boatstoolchests_page_boatchest"),
            _ => Loc.T("boatstoolchests_page_stool") + " " + slot
        };
        ModLog.Verbose($"ChestsPage.SlotName: slot {slot}, returns {name}");
        return name;
    }
}
