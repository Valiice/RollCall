namespace RollCall.Core;

public readonly record struct CardInputs(bool HasLoot, bool HasResults, bool LootWindowOpen, bool WaitingOnOthers, bool DutyDone, bool CardOpen, bool ResultsDuringDuty = false);

public enum Dismissal
{
    None,
    CloseButton,
    LootWindow,
}

public sealed class CardVisibility
{
    private static readonly TimeSpan AutoCloseWindow = TimeSpan.FromSeconds(1);

    private bool lootWindowWasOpen;
    private bool wasWaitingOnOthers;
    private TimeSpan sinceLastOwnRoll;
    private bool? forced;

    public bool Shown { get; private set; }

    public bool WasActive { get; private set; }

    public Dismissal Dismissal { get; private set; }

    public void Toggle(bool cardOpen) => this.forced = !cardOpen;

    public void ForceOpen() => this.forced = true;

    public bool Update(CardInputs now, TimeSpan elapsed)
    {
        this.sinceLastOwnRoll += elapsed;
        this.Dismissal = Dismissal.None;
        var active = now.HasLoot || now.HasResults;

        // Only we and the close button change whether the card is open, so a mismatch means the user closed it.
        if (this.Shown && !now.CardOpen)
        {
            this.forced = false;
            this.Dismissal = Dismissal.CloseButton;
        }

        if (this.WasActive && !active)
            this.forced = null;
        if (now.WaitingOnOthers && !this.wasWaitingOnOthers)
            this.sinceLastOwnRoll = TimeSpan.Zero;
        this.wasWaitingOnOthers = now.WaitingOnOthers;

        // The game closes the loot window itself after our last roll; only a close by the user hides the card.
        var closedByGame = now.WaitingOnOthers && this.sinceLastOwnRoll < AutoCloseWindow;
        if (now.HasLoot && this.lootWindowWasOpen && !now.LootWindowOpen && !closedByGame)
        {
            this.forced = false;
            this.Dismissal = Dismissal.LootWindow;
        }

        if (this.forced == false && (!active || (now.LootWindowOpen && !this.lootWindowWasOpen)))
            this.forced = null;
        this.WasActive = active;
        this.lootWindowWasOpen = now.LootWindowOpen;
        this.Shown = this.forced
            ?? ((now.HasResults && (now.DutyDone || now.ResultsDuringDuty)) || (now.HasLoot && (now.LootWindowOpen || (now.DutyDone && now.WaitingOnOthers))));
        return this.Shown;
    }
}
