// ChestRepacker.cs - applies the re-pack rule (ChestRepack) to a chest's items in its ZDO.

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     Reads the items of a stool chest ZDO, lets <see cref="ChestRepack" /> decide the new stacks and cells and writes
///     the result back. The caller must own the ZDO. The total of every item is checked before anything is written.
/// </summary>
internal static class ChestRepacker
{
    /// True when the chest was changed (a stack merged or a cell moved).
    internal static bool Apply(ZDO chest)
    {
        bool changed = false;
        byte[] bytes = chest.GetByteArray(ZDOVars.s_items);
        if (bytes != null && StoolChestSize.TryRead(chest, out int width, out int height))
        {
            var inventory = new Inventory("repack", null, width, height);
            inventory.Load(new ZPackage(bytes));
            var items = inventory.GetAllItems().OrderBy(i => i.m_gridPos.y)
                .ThenBy(i => i.m_gridPos.x).ToList();
            var input = items.Select(i =>
                new RepackItem(i.m_dropPrefab != null ? i.m_dropPrefab.name : i.m_shared.m_name,
                    i.m_stack, i.m_quality, i.m_variant, i.m_shared.m_maxStackSize)).ToList();
            List<RepackPlace> plan = ChestRepack.Plan(input, width, height);
            bool sameTotal = plan.Sum(p => p.Stack) == input.Sum(i => i.Stack);
            bool differs = plan.Count != items.Count || plan.Where((p, n) =>
                p.Stack != items[p.Source].m_stack || p.X != items[p.Source].m_gridPos.x ||
                p.Y != items[p.Source].m_gridPos.y || p.Source != n).Any();
            if (sameTotal && differs)
            {
                var target = new Inventory("repacked", null, width, height);
                foreach (RepackPlace place in plan)
                {
                    ItemDrop.ItemData moved = items[place.Source].Clone();
                    moved.m_stack = place.Stack;
                    target.AddItem(moved, new Vector2i(place.X, place.Y));
                }

                var package = new ZPackage();
                target.Save(package);
                chest.Set(ZDOVars.s_items, package.GetArray());
                changed = true;
            }

            ModLog.Verbose($"ChestRepacker.Apply: {items.Count} stacks to {plan.Count}, same total {sameTotal}, " +
                           $"returns {changed}");
        }
        else
        {
            ModLog.Verbose($"ChestRepacker.Apply: chest has no items or no size, returns {changed}");
        }

        return changed;
    }
}
