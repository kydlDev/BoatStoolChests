// LockBookTests.cs - unit tests of the chest locks of the stool windows (D-027): one holder per chest.

using System.Collections.Generic;
using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class LockBookTests
{
    private const string Ship = "1:10";

    [Test]
    public void Acquire_AFreeChestIsTakenAndStaysWithItsHolder()
    {
        var book = new LockBook();
        Assert.That(book.TryAcquire(Ship, 2, 7), Is.True);
        Assert.That(book.HolderOf(Ship, 2), Is.EqualTo(7));
        Assert.That(book.TryAcquire(Ship, 2, 7), Is.True, "the holder asking again keeps it");
    }

    [Test]
    public void Acquire_AChestAnotherPlayerHoldsIsRefused()
    {
        var book = new LockBook();
        book.TryAcquire(Ship, 2, 7);
        Assert.That(book.TryAcquire(Ship, 2, 8), Is.False);
        Assert.That(book.HolderOf(Ship, 2), Is.EqualTo(7));
        Assert.That(book.TryAcquire(Ship, 3, 8), Is.True, "another chest of the same boat is free");
        Assert.That(book.TryAcquire("1:11", 2, 8), Is.True, "the same slot of another boat is free");
    }

    [Test]
    public void Release_OnlyTheHolderCanLetGo()
    {
        var book = new LockBook();
        book.TryAcquire(Ship, 2, 7);
        Assert.That(book.Release(Ship, 2, 8), Is.False);
        Assert.That(book.Release(Ship, 2, 7), Is.True);
        Assert.That(book.HolderOf(Ship, 2), Is.EqualTo(LockBook.NoHolder));
    }

    [Test]
    public void ReleaseShip_FreesEveryChestOfThePlayerOnThatBoatOnly()
    {
        var book = new LockBook();
        book.TryAcquire(Ship, 0, 7);
        book.TryAcquire(Ship, 3, 7);
        book.TryAcquire(Ship, 4, 8);
        book.TryAcquire("1:11", 1, 7);
        Assert.That(book.ReleaseShip(Ship, 7), Is.EqualTo(new[] { 0, 3 }));
        Assert.That(book.HolderOf(Ship, 4), Is.EqualTo(8));
        Assert.That(book.HolderOf("1:11", 1), Is.EqualTo(7));
    }

    [Test]
    public void ReleaseGone_FreesWhatPlayersWhoLeftHeld()
    {
        var book = new LockBook();
        book.TryAcquire(Ship, 1, 7);
        book.TryAcquire(Ship, 2, 8);
        List<(string Ship, int Slot)> freed = book.ReleaseGone(new long[] { 8 });
        Assert.That(freed, Is.EqualTo(new[] { (Ship, 1) }));
        Assert.That(book.HolderOf(Ship, 1), Is.EqualTo(LockBook.NoHolder));
        Assert.That(book.HolderOf(Ship, 2), Is.EqualTo(8));
    }

    [Test]
    public void Blocks_AChestHeldByAnotherPlayerBlocksTheVanillaView()
    {
        var book = new LockBook();
        book.TryAcquire(Ship, 2, 7);
        Assert.That(book.Blocks(Ship, 2, 8), Is.True);
        Assert.That(book.Blocks(Ship, 2, 7), Is.False, "the holder is not blocked by their own lock");
        Assert.That(book.Blocks(Ship, 3, 8), Is.False);
        Assert.That(book.Blocks("1:11", 2, 8), Is.False);
    }

    [Test]
    public void Blocks_TheMastOverviewIsBlockedByAnyHeldChestOfTheBoat()
    {
        var book = new LockBook();
        Assert.That(book.Blocks(Ship, LockBook.MastView, 8), Is.False);
        book.TryAcquire(Ship, 5, 7);
        Assert.That(book.Blocks(Ship, LockBook.MastView, 8), Is.True);
        Assert.That(book.Blocks(Ship, LockBook.MastView, 7), Is.False);
    }

    [Test]
    public void Clear_ForgetsEveryLock()
    {
        var book = new LockBook();
        book.TryAcquire(Ship, 1, 7);
        book.Clear();
        Assert.That(book.HasAny, Is.False);
    }
}
