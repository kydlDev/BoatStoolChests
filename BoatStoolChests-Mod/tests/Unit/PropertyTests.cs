// PropertyTests.cs - FsCheck rules that must hold for every input of the pure chest rules.

using System;
using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;
using BoatStoolChests.Tests.Common;
using FsCheck;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class PropertyTests
{
    private const int Max = 50;

    // kind 3 does not stack; amounts 1..50
    private static Gen<RepackItem> Item()
    {
        return from kind in Gen.Choose(0, 3)
               from stack in Gen.Choose(1, Max)
               select new RepackItem("item" + kind, kind == 3 ? 1 : stack, 1, 0, kind == 3 ? 1 : Max);
    }

    private static Arbitrary<RepackItem[]> Items()
    {
        return (from n in Gen.Choose(0, 40) from items in Gen.ArrayOf(n, Item()) select items).ToArbitrary();
    }

    private static int Total(IEnumerable<RepackItem> items, string prefab)
    {
        return items.Where(i => i.Prefab == prefab).Sum(i => i.Stack);
    }

    [Test]
    public void Repack_KeepsEveryItemAndLeavesAtMostOnePartialStackPerKind()
    {
        Props.Check(Prop.ForAll(Items(), items =>
        {
            List<RepackPlace> plan = ChestRepack.Plan(items, 8, 100);
            var result = plan.Select(p => new RepackItem(items[p.Source].Prefab, p.Stack, 1, 0,
                items[p.Source].MaxStack)).ToList();
            bool kept = items.Select(i => i.Prefab).Distinct().All(k => Total(items, k) == Total(result, k));
            bool tidy = result.GroupBy(r => r.Prefab).All(g => g.Count(s => s.Stack < s.MaxStack) <= 1);
            bool cells = plan.Select(p => (p.X, p.Y)).Distinct().Count() == plan.Count && plan.All(p => p.X < 8);
            return kept && tidy && cells;
        }));
    }

    [Test]
    public void SlotPlan_LosesNothingAndStaysInsideEveryWidth()
    {
        var slots = (from n in Gen.Choose(1, 6)
                     from sizes in Gen.ArrayOf(n, from w in Gen.Choose(2, 8)
                                                  from h in Gen.Choose(1, 4)
                                                  select new SlotSize(w, h))
                     select sizes).ToArbitrary();
        Props.Check(Prop.ForAll(Items(), slots, (items, sizes) =>
        {
            List<SlotPlace> plan = SlotPlan.Distribute(items, sizes);
            bool kept = plan.Sum(p => p.Place.Stack) == items.Sum(i => i.Stack);
            bool inside = plan.All(p => p.Place.X < sizes[p.Slot].Width);
            bool full = plan.Where(p => p.Slot < sizes.Length - 1).All(p => p.Place.Y < sizes[p.Slot].Height);
            return kept && inside && full;
        }));
    }

    [Test]
    public void LockBook_NeverGivesAHeldChestToSomeoneElse()
    {
        var moves = (from n in Gen.Choose(1, 60)
                     from all in Gen.ArrayOf(n, Gen.ArrayOf(3, Gen.Choose(0, 3)))
                     select all).ToArbitrary();
        Props.Check(Prop.ForAll(moves, all =>
        {
            var book = new LockBook();
            bool ok = true;
            foreach (int[] move in all)
            {
                int slot = move[1];
                long player = move[2] + 1;
                long before = book.HolderOf("boat", slot);
                if (move[0] < 2)
                {
                    bool got = book.TryAcquire("boat", slot, player);
                    ok &= got == (before == LockBook.NoHolder || before == player);
                }
                else
                {
                    book.ReleaseShip("boat", player);
                    ok &= book.HolderOf("boat", slot) != player;
                }
            }

            return ok;
        }));
    }

    [Test]
    public void Missing_IsExactlyTheDropPerKind()
    {
        var stacks = (from n in Gen.Choose(0, 5)
                      from all in Gen.ArrayOf(n, from amount in Gen.Choose(1, 100) select amount)
                      select all.Select((a, i) => new CraftStack("item" + i, 1, 0, a)).ToArray()).ToArbitrary();
        Props.Check(Prop.ForAll(stacks, stacks, (before, now) =>
        {
            List<CraftStack> missing = CraftStack.Missing(before, now);
            return before.All(b =>
            {
                int left = now.Where(n => n.Prefab == b.Prefab).Sum(n => n.Amount);
                int lost = missing.Where(m => m.Prefab == b.Prefab).Sum(m => m.Amount);
                return lost == Math.Max(0, b.Amount - left);
            });
        }));
    }

    [Test]
    public void Expired_KeepsTheNewestOfTheWorld()
    {
        var stamps = (from n in Gen.Choose(0, 30)
                      from all in Gen.ArrayOf(n, Gen.Choose(0, 99999))
                      select all.Distinct().ToArray()).ToArbitrary();
        Props.Check(Prop.ForAll(stamps, Gen.Choose(0, 25).ToArbitrary(), (all, keep) =>
        {
            var names = all.Select(s => SnapshotNames.FileName(1, s.ToString("00000"))).ToList();
            List<string> expired = SnapshotNames.Expired(names, 1, keep);
            var kept = names.Except(expired).ToList();
            return kept.Count == Math.Min(keep, names.Count) &&
                   expired.All(e => kept.All(k => string.CompareOrdinal(k, e) > 0));
        }));
    }

    [Test]
    public void StoolChest_IsAlwaysFiveToEightWideAndAtLeastTwoHigh()
    {
        Props.Check(Prop.ForAll(Gen.Choose(-10, 100).ToArbitrary(), Gen.Choose(-10, 100).ToArbitrary(),
            (w, h) => ChestSize.Width(w) >= 5 && ChestSize.Width(w) <= 8 && ChestSize.Height(h) >= 2 &&
                      (h < 2 || ChestSize.Height(h) == h)));
    }
}
