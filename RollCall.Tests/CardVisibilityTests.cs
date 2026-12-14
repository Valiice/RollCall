using RollCall.Core;
using Xunit;

namespace RollCall.Tests;

public class CardVisibilityTests
{
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan Later = TimeSpan.FromSeconds(2);

    private readonly CardVisibility card = new();

    private bool Tick(bool loot = false, bool window = false, bool waiting = false, bool done = false, bool results = false, bool? cardOpen = null, TimeSpan? elapsed = null) =>
        this.card.Update(new CardInputs(loot, results, window, waiting, done, cardOpen ?? this.card.Shown), elapsed ?? Step);

    [Fact]
    public void ShowsWhileLootWindowIsOpen()
    {
        Assert.False(this.Tick());
        Assert.True(this.Tick(loot: true, window: true));
    }

    [Fact]
    public void GameClosingWindowAfterLastRollHidesWithoutDismissing()
    {
        this.Tick(loot: true, window: true);

        Assert.False(this.Tick(loot: true, waiting: true));
        Assert.Equal(Dismissal.None, this.card.Dismissal);
    }

    [Fact]
    public void StaysUpAfterDutyWhileWaitingOnOthers()
    {
        this.Tick(loot: true, window: true, done: true);

        Assert.True(this.Tick(loot: true, waiting: true, done: true));
    }

    [Fact]
    public void UserClosingLootWindowDismissesUntilItReopens()
    {
        this.Tick(loot: true, window: true, waiting: true, done: true);

        Assert.False(this.Tick(loot: true, waiting: true, done: true, elapsed: Later));
        Assert.Equal(Dismissal.LootWindow, this.card.Dismissal);
        Assert.False(this.Tick(loot: true, waiting: true, done: true));
        Assert.True(this.Tick(loot: true, window: true, waiting: true, done: true));
    }

    [Fact]
    public void CloseButtonDismissesUntilLootClears()
    {
        this.Tick(loot: true, window: true);

        Assert.False(this.Tick(loot: true, window: true, cardOpen: false));
        Assert.Equal(Dismissal.CloseButton, this.card.Dismissal);
        Assert.False(this.Tick(loot: true, window: true));
        this.Tick();
        Assert.True(this.Tick(loot: true, window: true));
    }

    [Fact]
    public void ResultsOnlyShowTheCardAfterTheDuty()
    {
        Assert.False(this.Tick(results: true));
        Assert.True(this.Tick(results: true, done: true));
    }

    [Fact]
    public void ResultsShowDuringTheDutyWhenAskedTo()
    {
        Assert.True(this.card.Update(new CardInputs(false, true, false, false, false, false, ResultsDuringDuty: true), Step));
    }

    [Fact]
    public void DismissedCardStaysHiddenForResults()
    {
        this.Tick(loot: true, window: true, done: true);
        this.Tick(loot: true, window: true, done: true, cardOpen: false);

        Assert.False(this.Tick(loot: true, results: true, window: true, done: true));
    }

    [Fact]
    public void CommandShowsAndHidesWithoutLoot()
    {
        this.card.Toggle(cardOpen: false);
        Assert.True(this.Tick());
        Assert.True(this.Tick());

        this.card.Toggle(cardOpen: true);
        Assert.False(this.Tick());
    }
}
