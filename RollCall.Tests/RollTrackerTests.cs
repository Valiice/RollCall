using RollCall.Core;
using Xunit;

namespace RollCall.Tests;

public class RollTrackerTests
{
    private static readonly Player A = new("A", 1), B = new("B", 1), C = new("C", 1);
    private static readonly Player[] Party = [A, B, C];

    private readonly RollTracker tracker = new();

    private static LootSlot Slot(uint chest, uint item, float time = 60, bool acted = true) => new(chest, item, time, acted, time);

    private void Update(params LootSlot[] slots) => this.tracker.Update(slots, Party, []);

    private IReadOnlyList<Row> Rows(uint item) => this.tracker.Items.Single(i => i.ItemId == item).Rows;

    private Label LabelOf(uint item, Player p) => this.Rows(item).Single(r => r.Player == p).Label;

    [Fact]
    public void NobodyActedAllWaiting()
    {
        this.Update(Slot(1, 10), Slot(1, 11));

        Assert.Equal(Party, this.Rows(10).Select(r => r.Player));
        Assert.All(this.Rows(10), r => Assert.Equal(Label.Waiting, r.Label));
    }

    [Fact]
    public void ActorIsHiddenFromThatItem()
    {
        this.tracker.Acted(A, 10);
        this.Update(Slot(1, 10), Slot(1, 11));

        Assert.Equal([B, C], this.Rows(10).Select(r => r.Player));
    }

    [Fact]
    public void ActedOnOtherItemInChestIsPresent()
    {
        this.tracker.Acted(A, 10);
        this.Update(Slot(1, 10), Slot(1, 11));

        Assert.Equal(Label.Present, this.LabelOf(11, A));
        Assert.Equal(Label.Waiting, this.LabelOf(11, B));
    }

    [Fact]
    public void ActedOnItemInOtherChestStillWaiting()
    {
        this.tracker.Acted(A, 20);
        this.Update(Slot(1, 10), Slot(2, 20));

        Assert.Equal(Label.Waiting, this.LabelOf(10, A));
    }

    [Fact]
    public void PresenceSurvivesItsItemBeingAwarded()
    {
        this.tracker.Acted(A, 10);
        this.Update(Slot(1, 10), Slot(1, 11));
        this.Update(Slot(1, 11));

        Assert.Equal(Label.Present, this.LabelOf(11, A));
    }

    [Fact]
    public void RosterMemberLeavesDropsFromRows()
    {
        this.Update(Slot(1, 10));
        this.tracker.Update([Slot(1, 10)], [A, B], []);

        Assert.Equal([A, B], this.Rows(10).Select(r => r.Player));
    }

    [Fact]
    public void EmptyRosterNoRowsNotWaitingOnOthers()
    {
        this.tracker.Update([Slot(1, 10)], [], []);

        Assert.Empty(this.Rows(10));
        Assert.False(this.tracker.WaitingOnOthers);
    }

    [Fact]
    public void WaitingOnOthersOnlyWhenWeActedOnEverything()
    {
        this.Update(Slot(1, 10), Slot(1, 11, acted: false));
        Assert.False(this.tracker.WaitingOnOthers);
        Assert.False(this.tracker.Items.Single(i => i.ItemId == 11).SelfActed);

        this.Update(Slot(1, 10), Slot(1, 11));
        Assert.True(this.tracker.WaitingOnOthers);
        Assert.True(this.tracker.Items.Single(i => i.ItemId == 11).SelfActed);
    }

    [Fact]
    public void DuplicateItemInChestOneRow()
    {
        this.Update(Slot(1, 10), Slot(1, 10));

        Assert.Single(this.tracker.Items);
    }

    [Fact]
    public void TimedOutNonActorIsIdleNextChest()
    {
        this.Update(Slot(1, 10, 0.5f));
        this.Update();
        this.Update(Slot(2, 20));

        Assert.Equal(Label.Idle, this.LabelOf(20, B));
    }

    [Fact]
    public void ResolvedEarlyLeavesNobodyIdle()
    {
        this.Update(Slot(1, 10, 40));
        this.Update();
        this.Update(Slot(2, 20));

        Assert.All(this.Rows(20), r => Assert.Equal(Label.Waiting, r.Label));
    }

    [Fact]
    public void ActingClearsIdle()
    {
        this.Update(Slot(1, 10, 0.5f));
        this.Update();
        this.tracker.Acted(B, 20);
        this.Update(Slot(2, 20), Slot(2, 21));
        this.Update(Slot(3, 30));

        Assert.Equal(Label.Waiting, this.LabelOf(30, B));
        Assert.Equal(Label.Idle, this.LabelOf(30, C));
    }

    [Fact]
    public void ActedOnSiblingThenTimeoutIsNotIdle()
    {
        this.tracker.Acted(A, 10);
        this.Update(Slot(1, 10, 0.5f), Slot(1, 11, 0.5f));
        this.Update();
        this.Update(Slot(2, 20));

        Assert.Equal(Label.Waiting, this.LabelOf(20, A));
        Assert.Equal(Label.Idle, this.LabelOf(20, B));
    }

    [Fact]
    public void ActedInAnotherPendingChestDuringTimeoutIsNotIdle()
    {
        this.tracker.Acted(A, 20);
        this.Update(Slot(1, 10, 0.5f), Slot(2, 20));
        this.Update(Slot(2, 20));
        this.Update(Slot(3, 30));

        Assert.Equal(Label.Waiting, this.LabelOf(30, A));
        Assert.Equal(Label.Idle, this.LabelOf(30, B));
    }

    [Fact]
    public void ActedElsewhereWhileItemWasPendingIsNotIdle()
    {
        this.Update(Slot(1, 10), Slot(2, 20));
        this.tracker.Acted(A, 20);
        this.Update(Slot(1, 10), Slot(2, 20));
        this.Update(Slot(1, 10, 0.5f));
        this.Update();
        this.Update(Slot(3, 30));

        Assert.Equal(Label.Waiting, this.LabelOf(30, A));
        Assert.Equal(Label.Idle, this.LabelOf(30, B));
    }

    [Fact]
    public void ItemFirstSeenLateIsMarkedAndBlamesNobody()
    {
        this.tracker.Update([new LootSlot(1, 10, 0.5f, true)], Party, []);
        Assert.True(this.tracker.Items.Single().MissedStart);

        this.Update();
        this.Update(Slot(2, 20));
        Assert.False(this.tracker.Items.Single().MissedStart);
        Assert.All(this.Rows(20), r => Assert.Equal(Label.Waiting, r.Label));
    }

    [Fact]
    public void RowsSortIdleWaitingPresent()
    {
        this.Update(Slot(1, 10, 0.5f));
        this.tracker.Acted(A, 10);
        this.tracker.Acted(C, 10);
        this.Update(Slot(1, 10, 0.5f));
        this.Update();
        this.tracker.Acted(C, 21);
        this.Update(Slot(2, 20), Slot(2, 21));

        Assert.Equal([Label.Idle, Label.Waiting, Label.Present], this.Rows(20).Select(r => r.Label));
    }

    [Fact]
    public void SameItemIdInNextChestActionsDoNotCarryOver()
    {
        this.tracker.Acted(A, 10);
        this.Update(Slot(1, 10));
        this.Update();
        this.Update(Slot(2, 10));

        Assert.Contains(this.Rows(10), r => r.Player == A);
    }

    [Fact]
    public void SameItemInTwoPendingChestsTracksEachCopy()
    {
        IReadOnlyList<Player> Copy(uint chest) => [.. this.tracker.Items.Single(i => i.Chest == chest).Rows.Select(r => r.Player)];

        this.tracker.Acted(A, 10);
        this.Update(Slot(1, 10, 100));
        this.Update(Slot(1, 10, 100), Slot(2, 10, 290));
        Assert.DoesNotContain(A, Copy(1));
        Assert.Contains(A, Copy(2));

        this.tracker.Acted(A, 10);
        this.Update(Slot(1, 10, 100), Slot(2, 10, 290));
        Assert.DoesNotContain(A, Copy(2));

        this.Update(Slot(2, 10, 290));
        Assert.DoesNotContain(A, Copy(2));
    }

    [Fact]
    public void OutsideActorWidensThatItemOnly()
    {
        Player d = new("D", 1), e = new("E", 1);
        this.tracker.Acted(d, 10);
        this.tracker.Update([Slot(1, 10), Slot(1, 11)], Party, [A, B, C, d, e]);

        Assert.Equal([A, B, C, e], this.Rows(10).Select(r => r.Player));
        Assert.Equal(Party, this.Rows(11).Select(r => r.Player));
    }

    [Fact]
    public void UnknownActorDoesNotWiden()
    {
        this.tracker.Acted(new Player("X", 9), 10);
        this.tracker.Update([Slot(1, 10)], Party, [A, B, C, new Player("D", 1)]);

        Assert.Equal(Party, this.Rows(10).Select(r => r.Player));
    }

    [Fact]
    public void QuietUpdateOnlyMovesTheTimer()
    {
        this.Update(Slot(1, 10, 60));
        var before = this.tracker.Items[0];

        this.Update(Slot(1, 10, 59));

        Assert.Same(before, this.tracker.Items[0]);
        Assert.Equal(59, before.TimeLeft);
    }

    [Fact]
    public void RosterChangeRebuildsRows()
    {
        this.Update(Slot(1, 10));
        this.tracker.Update([Slot(1, 10)], [A, B], []);

        Assert.Equal([A, B], this.Rows(10).Select(r => r.Player));
    }

    [Fact]
    public void BlockersCountsEachWaitingPlayerOnce()
    {
        this.tracker.Acted(A, 10);
        this.Update(Slot(1, 10), Slot(1, 11));

        Assert.Equal(3, this.tracker.Blockers);
    }

    [Fact]
    public void AwardedItemShowsRollsWithWinnerFirst()
    {
        this.Update(Slot(1, 10));
        this.tracker.Rolled(A, 10, "Greed", 92);
        this.tracker.Rolled(B, 10, "Need", 55);
        this.tracker.Won(B, 10);

        var result = Assert.Single(this.tracker.Results);
        Assert.Equal([new Roll("B", "Need 55", true), new Roll("A", "Greed 92", false)], result.Rolls);
    }

    [Fact]
    public void ResultExpiresAfterLingering()
    {
        this.Update(Slot(1, 10));
        this.tracker.Rolled(A, 10, "Need", 55);
        this.tracker.Won(A, 10);

        this.tracker.Update([], Party, [], 29);
        Assert.Single(this.tracker.Results);
        this.tracker.Update([], Party, [], 2);
        Assert.Empty(this.tracker.Results);
    }

    [Fact]
    public void ZeroResultSecondsKeepsNoResults()
    {
        this.tracker.ResultSeconds = 0;
        this.Update(Slot(1, 10));
        this.tracker.Rolled(A, 10, "Need", 55);
        this.tracker.Won(A, 10);

        Assert.Empty(this.tracker.Results);
    }

    [Fact]
    public void ObtainOrRollForUntrackedItemIsIgnored()
    {
        this.Update(Slot(1, 10));
        this.tracker.Rolled(A, 99, "Need", 55);
        this.tracker.Won(A, 99);

        Assert.Empty(this.tracker.Results);
    }

    [Fact]
    public void TrackedItemObtainedWithoutRollsShowsWinnerOnly()
    {
        this.Update(Slot(1, 10));
        this.tracker.Won(A, 10);

        Assert.Equal([new Roll("A", "no roll", true)], Assert.Single(this.tracker.Results).Rolls);
        this.tracker.ClearResults();
        Assert.Empty(this.tracker.Results);
    }

    [Fact]
    public void ResetClearsEverything()
    {
        this.Update(Slot(1, 10, 0.5f));
        this.tracker.Acted(A, 10);
        this.Update();
        this.tracker.Reset();
        Assert.Empty(this.tracker.Items);

        this.Update(Slot(2, 10));
        Assert.All(this.Rows(10), r => Assert.Equal(Label.Waiting, r.Label));
        Assert.Contains(this.Rows(10), r => r.Player == A);
    }
}
