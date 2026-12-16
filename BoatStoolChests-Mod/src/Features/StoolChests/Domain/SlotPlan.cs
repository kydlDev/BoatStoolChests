// SlotPlan.cs - pure rule: spreads stacks over a row of chests (boat chest first, then the stools in order).

using System.Collections.Generic;
using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     Idea S1 (D-022): the items a player saw in one chest view are spread over the chests (slots) behind it. Stacks
///     are merged first (D-010), then every slot is filled in reading order until its cells are used, then the next
///     one. What does not fit goes into the last slot as extra rows (the game keeps rows beyond the height, D-008).
///     With one slot this is also the layout for showing a chest in another width. Pure: no Unity / Valheim types.
/// </summary>
internal static class SlotPlan
{
    /// One entry per merged stack: the slot it goes to and its place (source item, stack, cell) in that slot.
    internal static List<SlotPlace> Distribute(IReadOnlyList<RepackItem> items, IReadOnlyList<SlotSize> slots)
    {
        var result = new List<SlotPlace>();
        if (slots.Count > 0)
        {
            List<RepackPlace> merged = ChestRepack.Plan(items, 1, items.Count);
            int slot = 0;
            int used = 0;
            foreach (RepackPlace stack in merged)
            {
                while (slot < slots.Count - 1 && used >= slots[slot].Cells)
                {
                    slot++;
                    used = 0;
                }

                int width = slots[slot].Width < 1 ? 1 : slots[slot].Width;
                result.Add(new SlotPlace(slot, new RepackPlace(stack.Source, stack.Stack, used % width, used / width)));
                used++;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SlotPlan.Distribute(items={items.Count}, slots={slots.Count}): returns {result.Count}");
        }

        return result;
    }
}

/// <summary>The size of one chest (slot) in cells.</summary>
public readonly struct SlotSize
{
    public SlotSize(int width, int height)
    {
        Width = width;
        Height = height;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SlotSize({width}, {height})");
        }
    }

    public int Width { get; }
    public int Height { get; }
    public int Cells => Width * Height;
}

/// <summary>A merged stack and the slot it goes to.</summary>
public readonly struct SlotPlace
{
    public SlotPlace(int slot, RepackPlace place)
    {
        Slot = slot;
        Place = place;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SlotPlace(slot={slot}, x={place.X}, y={place.Y}, stack={place.Stack})");
        }
    }

    public int Slot { get; }
    public RepackPlace Place { get; }
}
