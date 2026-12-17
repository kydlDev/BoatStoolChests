// CraftItems.cs - game items as the pure crafting rule sees them.

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>Names and counts of item stacks.</summary>
internal static class CraftItems
{
    internal static string Name(ItemDrop.ItemData item)
    {
        string name = item.m_dropPrefab != null ? item.m_dropPrefab.name : item.m_shared.m_name;
        ModLog.Verbose($"CraftItems.Name: returns {name}");
        return name;
    }

    internal static List<CraftStack> Count(IEnumerable<ItemDrop.ItemData> items)
    {
        List<CraftStack> counts =
            CraftStack.Total(items.Select(i => new CraftStack(Name(i), i.m_quality, i.m_variant, i.m_stack)));
        ModLog.Verbose($"CraftItems.Count: returns {counts.Count} kinds");
        return counts;
    }
}
