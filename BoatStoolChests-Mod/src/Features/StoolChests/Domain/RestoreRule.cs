// RestoreRule.cs - pure rule: which chests of a boat an admin restore may fill from the journal.

using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     D-024: the F6 admin button restores a boat's chests from the journal, but only chests that are empty now and
///     have items in the journal. A chest that holds anything is never overwritten, so a restore cannot delete items,
///     and running it twice does not duplicate them (the second run finds the chests filled). Pure: counts only.
/// </summary>
internal static class RestoreRule
{
    /// Per slot: true when the slot is empty now and the journal has items for it.
    internal static bool[] Slots(int[] itemsNow, int[] itemsInJournal)
    {
        bool[] restore = new bool[itemsNow.Length];
        for (int s = 0; s < itemsNow.Length; s++)
        {
            restore[s] = itemsNow[s] == 0 && s < itemsInJournal.Length && itemsInJournal[s] > 0;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RestoreRule.Slots(now={string.Join(",", itemsNow)}, " +
                            $"journal={string.Join(",", itemsInJournal)}): returns {string.Join(",", restore)}");
        }

        return restore;
    }
}
