// BoatSizeWatcher.cs - looks at the loaded boats every two seconds, so a boat chest another mod resized is noticed.

// kydl:read-only-observer - only reads the boats' chests; it never drives a creature.

using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-041: the layout of a boat is read when something asks for it, so a boat chest that another mod resizes while
///     the game runs was noticed late: the stool chests kept their old size and an admin's game told the server late.
///     Every two seconds this asks for the layout of each loaded boat with stool chests; LayoutOf compares the live
///     chest with the size it knows, takes a new size and reports it to the server.
/// </summary>
internal sealed class BoatSizeWatcher : MonoBehaviour
{
    private const float Interval = 2f;
    private float _next;

    private void Update()
    {
        bool due = Time.unscaledTime >= _next;
        int boats = 0;
        if (due)
        {
            _next = Time.unscaledTime + Interval;
            boats = Watch();
        }

        ModLog.Every("BoatSizeWatcher.Update", 30f, $"BoatSizeWatcher.Update: due {due}, boats {boats}");
    }

    /// Reads the layout of every loaded boat with stool chests; returns how many there are.
    internal static int Watch()
    {
        int found = 0;
        if (VanillaChestViews.Active && ZNetScene.instance != null)
        {
            foreach (Ship ship in Object.FindObjectsByType<Ship>(FindObjectsSortMode.None))
            {
                ZNetView view = ship.GetComponent<ZNetView>();
                ZDO zdo = view != null && BoatIdentity.IsSupportedBoat(view) ? view.GetZDO() : null;
                if (zdo != null && VanillaChestViews.LayoutOf(zdo) != null)
                {
                    found++;
                }
            }
        }

        ModLog.Every("BoatSizeWatcher.Watch", 30f, $"BoatSizeWatcher.Watch: returns {found} boats");
        return found;
    }
}
