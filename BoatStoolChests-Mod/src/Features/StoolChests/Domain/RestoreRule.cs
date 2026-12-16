// RestoreRule.cs - pure rule: is a chest's loss a glitch an admin may restore, or a change a player made?

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     D-025: the journal row of a chest is its last legitimate content (written whenever a chest window closes or the
///     server itself changes the chest). A chest may be restored only when, while nobody has it open, it holds LESS
///     than its journal row and nothing that the row does not have: items vanished without a chest window, which only a
///     glitch does. A player who took items into the inventory closed the window, so the row already shows the smaller
///     content and nothing is restorable. Counts are per item kind (prefab, quality, variant). Pure.
/// </summary>
internal static class RestoreRule
{
    /// True when the chest lost items against its journal row and holds nothing the row does not have.
    internal static bool IsRestorable(IReadOnlyDictionary<string, int> now, IReadOnlyDictionary<string, int> journal)
    {
        bool onlyKnown = now.All(k => journal.TryGetValue(k.Key, out int saved) && k.Value <= saved);
        bool lost = journal.Any(k => !now.TryGetValue(k.Key, out int held) || held < k.Value);
        bool restorable = onlyKnown && lost;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RestoreRule.IsRestorable(now={now.Count} kinds, journal={journal.Count} kinds): " +
                            $"onlyKnown {onlyKnown}, lost {lost}, returns {restorable}");
        }

        return restorable;
    }
}
