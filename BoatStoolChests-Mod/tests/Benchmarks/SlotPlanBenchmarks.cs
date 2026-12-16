// SlotPlanBenchmarks.cs - BenchmarkDotNet benchmarks of the rules the server runs on every chest view swap.

using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Benchmarks;

/// Coverage benchmark (skill microbenchmarking, use case 1): SlotPlan.Distribute runs on every boat chest view swap,
/// mast overview and restore; the largest case is an Ashlands longship (boat chest + 17 stool chests, 8x4 each).
[MemoryDiagnoser]
public class SlotPlanBenchmarks
{
    private List<RepackItem> _items;
    private List<SlotSize> _slots;

    [Params(18, 144, 576)] public int Stacks { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        string[] prefabs = { "Wood", "Stone", "Resin", "Coins", "SwordIron", "FineWood" };
        _items = new List<RepackItem>(Stacks);
        for (int i = 0; i < Stacks; i++)
        {
            string prefab = prefabs[random.Next(prefabs.Length)];
            int maxStack = prefab == "SwordIron" ? 1 : 50;
            _items.Add(new RepackItem(prefab, random.Next(1, maxStack + 1), 1, 0, maxStack));
        }

        _slots = new List<SlotSize> { new(8, 4) };
        for (int s = 0; s < 17; s++)
        {
            _slots.Add(new SlotSize(8, 4));
        }
    }

    [Benchmark]
    public int Distribute()
    {
        return SlotPlan.Distribute(_items, _slots).Count;
    }
}
