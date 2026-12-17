// SnapshotNamesTests.cs - unit tests of the journal snapshot names and pruning (D-032).

using System;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class SnapshotNamesTests
{
    [Test]
    public void Name_HoldsWorldAndSortableUtcStamp()
    {
        string stamp = SnapshotNames.Stamp(new DateTime(2026, 12, 17, 9, 5, 7, 42, DateTimeKind.Utc));
        Assert.That(SnapshotNames.FileName(-5, stamp), Is.EqualTo("journal--5-20261217-090507-042.csv"));
    }

    [Test]
    public void Expired_KeepsTheNewestOfThisWorldOnly()
    {
        string[] names = new[]
        {
            "journal-7-20260101-000000-000.csv", "journal-7-20260301-000000-000.csv",
            "journal-7-20260201-000000-000.csv", "journal-8-20250101-000000-000.csv", "notes.txt"
        };
        Assert.That(SnapshotNames.Expired(names, 7, 2), Is.EqualTo(new[] { "journal-7-20260101-000000-000.csv" }));
        Assert.That(SnapshotNames.Expired(names, 7, 5), Is.Empty);
        Assert.That(SnapshotNames.Expired(names, 7, 0).Count(), Is.EqualTo(3));
    }
}
