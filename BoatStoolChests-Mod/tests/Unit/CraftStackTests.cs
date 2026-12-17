// CraftStackTests.cs - unit tests of what a crafting mod took out of a chest copy (D-033).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class CraftStackTests
{
    private static CraftStack Wood(int amount, int quality = 1)
    {
        return new CraftStack("Wood", quality, 0, amount);
    }

    [Test]
    public void Total_SumsOneKindAndKeepsOthersApart()
    {
        List<CraftStack> totals = CraftStack.Total(new[] { Wood(5), Wood(7), Wood(1, 2) });
        Assert.That(totals.Select(t => t.Amount), Is.EqualTo(new[] { 12, 1 }));
    }

    [Test]
    public void Missing_IsWhatWentAway()
    {
        List<CraftStack> missing =
            CraftStack.Missing(new[] { Wood(12), new CraftStack("Stone", 1, 0, 3) }, new[] { Wood(6) });
        Assert.That(missing.Select(m => m.Prefab + m.Amount), Is.EqualTo(new[] { "Wood6", "Stone3" }));
    }

    [Test]
    public void Missing_IgnoresAddedItems()
    {
        Assert.That(CraftStack.Missing(new[] { Wood(2) }, new[] { Wood(9) }), Is.Empty);
    }
}
