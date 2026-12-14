using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.Chat;
using Dalamud.Game.Command;
using Dalamud.Game.DutyState;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using RollCall.Core;
using RollCall.Windows;

namespace RollCall;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/rollcall";
    // Fires for Need, Greed and Pass alike, for every player whose loot we can see.
    private const uint CastLotMessage = 5180;
    // Rolls are only announced when the item is awarded, all at once, followed by who obtained it.
    private const uint RollMessage = 1231;
    private const uint ObtainMessage = 1232;
    // "Added to the loot list": arrives with every new chest, so it wakes the update loop.
    private const uint LootAddedMessage = 1254;
    private const string LootWindowName = "NeedGreed";
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan HiddenUpdateInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan SleepAfter = TimeSpan.FromSeconds(5);

    private readonly WindowSystem windowSystem = new("RollCall");
    private readonly RollTracker tracker = new();
    private readonly CardVisibility card = new();
    private readonly MainWindow mainWindow;
    private readonly ChangelogWindow changelogWindow;
    private readonly Configuration configuration;
    private DevBridge? devBridge;

    private bool awake;
    private bool tickNow;
    private TimeSpan idle;
    private TimeSpan sinceUpdate;
    private bool dutyDone;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Services>();
        var configuration = Configuration.Load(pluginInterface);
        Diagnostics.Enabled = configuration.DebugTrace;
        Diagnostics.Event("plugin loaded");
        this.configuration = configuration;
        this.tracker.ResultSeconds = configuration.ResultSeconds;
        var current = typeof(Plugin).Assembly.GetName().Version ?? new Version();
        var all = LoadChangelog();
        // Dev builds keep the csproj version, so notes for the next release would otherwise be hidden.
        var releases = pluginInterface.IsDev ? all : Changelog.Shipped(all, current);
        var seenUpTo = releases.Select(r => r.Version).Append(current).Max()!;
        this.changelogWindow = new ChangelogWindow(releases, configuration, () => MarkSeen(configuration, seenUpTo));
        this.mainWindow = new MainWindow(this.tracker, configuration);
        this.windowSystem.AddWindow(this.mainWindow);
        this.windowSystem.AddWindow(this.changelogWindow);

        var unseen = Changelog.Unseen(releases, configuration.LastSeenVersion, freshInstall: pluginInterface.Reason == PluginLoadReason.Installer);
        Diagnostics.Event($"changelog: last seen {configuration.LastSeenVersion ?? "none"}, running {current}, {releases.Count} releases, {unseen.Count} unseen, load reason {pluginInterface.Reason}");
        if (unseen.Count > 0)
            this.changelogWindow.Show(unseen);
        else
            MarkSeen(configuration, seenUpTo);

        // Dalamud never calls Dispose on a plugin whose ctor threw, so tear down ourselves.
        try
        {
            pluginInterface.UiBuilder.Draw += this.windowSystem.Draw;
            pluginInterface.UiBuilder.OpenMainUi += this.Toggle;
            pluginInterface.UiBuilder.OpenConfigUi += this.OpenSettings;
            Services.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, LootWindowName, this.OnLootWindowOpened);
            Services.ChatGui.LogMessage += this.OnLogMessage;
            Services.DutyState.DutyCompleted += this.OnDutyCompleted;
            Services.ClientState.TerritoryChanged += this.OnTerritoryChanged;
            Services.CommandManager.AddHandler(CommandName, new CommandInfo((_, _) => this.Toggle())
            {
                HelpMessage = "Show or hide the RollCall window.",
            });
            this.devBridge = new DevBridge(
                "RollCall",
                () => new
                {
                    windowOpen = this.mainWindow.IsOpen,
                    changelogOpen = this.changelogWindow.IsOpen,
                    lastSeen = this.configuration.LastSeenVersion,
                    discordDismissed = this.configuration.DiscordNoticeDismissed,
                    showHeaderLinks = this.configuration.ShowHeaderLinks,
                    trace = Diagnostics.Enabled,
                    awake = this.awake,
                    dutyDone = this.dutyDone,
                    waitingOnOthers = this.tracker.WaitingOnOthers,
                    blockers = this.tracker.Blockers,
                    items = this.tracker.Items,
                    results = this.tracker.Results,
                },
                new Dictionary<string, Action>
                {
                    ["open"] = () => { if (!this.mainWindow.IsOpen) this.Toggle(); },
                    ["close"] = () => { if (this.mainWindow.IsOpen) this.Toggle(); },
                    ["trace-on"] = () => Diagnostics.Enabled = true,
                    ["trace-off"] = () => Diagnostics.Enabled = false,
                    ["changelog"] = () => this.changelogWindow.Show([]),
                    ["close-changelog"] = () => this.changelogWindow.IsOpen = false,
                    ["discord-reset"] = () => this.configuration.DiscordNoticeDismissed = false,
                });
            this.Wake("plugin load");
        }
        catch
        {
            this.Teardown();
            throw;
        }
    }

    public void Dispose() => this.Teardown();

    private void Teardown()
    {
        this.devBridge?.Dispose();
        Services.CommandManager.RemoveHandler(CommandName);
        Services.ClientState.TerritoryChanged -= this.OnTerritoryChanged;
        Services.DutyState.DutyCompleted -= this.OnDutyCompleted;
        Services.ChatGui.LogMessage -= this.OnLogMessage;
        Services.AddonLifecycle.UnregisterListener(AddonEvent.PostSetup, LootWindowName, this.OnLootWindowOpened);
        Services.Framework.Update -= this.OnUpdate;
        Services.PluginInterface.UiBuilder.OpenConfigUi -= this.OpenSettings;
        Services.PluginInterface.UiBuilder.OpenMainUi -= this.Toggle;
        Services.PluginInterface.UiBuilder.Draw -= this.windowSystem.Draw;
        this.windowSystem.RemoveAllWindows();
    }

    private static IReadOnlyList<Release> LoadChangelog()
    {
        using var stream = typeof(Plugin).Assembly.GetManifestResourceStream("CHANGELOG.md");
        if (stream is null)
            return [];

        using var reader = new StreamReader(stream);
        return Changelog.Parse(reader.ReadToEnd());
    }

    private static void MarkSeen(Configuration config, Version seen)
    {
        var version = seen.ToString();
        if (config.LastSeenVersion == version)
            return;

        config.LastSeenVersion = version;
        config.Save();
        Diagnostics.Event($"changelog seen up to {version}");
    }

    private void Toggle()
    {
        this.card.Toggle(this.mainWindow.IsOpen);
        this.Wake("command");
    }

    private void OpenSettings()
    {
        this.mainWindow.ShowSettings = true;
        this.card.ForceOpen();
        this.Wake("settings");
    }

    private void OnLootWindowOpened(AddonEvent type, AddonArgs args) => this.Wake("loot window");

    private void Wake(string reason)
    {
        this.idle = TimeSpan.Zero;
        this.tickNow = true;
        if (this.awake)
            return;
        this.awake = true;
        this.sinceUpdate = TimeSpan.Zero;
        Services.Framework.Update += this.OnUpdate;
        Diagnostics.Event($"update loop started by {reason}");
    }

    private void Sleep()
    {
        this.awake = false;
        Services.Framework.Update -= this.OnUpdate;
        Diagnostics.Event("update loop stopped");
    }

    private void OnUpdate(IFramework framework)
    {
        this.sinceUpdate += framework.UpdateDelta;
        if (!this.tickNow && this.sinceUpdate < (this.card.Shown ? UpdateInterval : HiddenUpdateInterval))
            return;
        this.tickNow = false;
        var elapsed = this.sinceUpdate;
        this.sinceUpdate = TimeSpan.Zero;

        var slots = LootReader.Slots();
        var hasLoot = slots.Count > 0;
        if (hasLoot || this.card.WasActive || this.tracker.Results.Count > 0)
        {
            var (party, alliance) = LootReader.Roster();
            this.tracker.Update(slots, party, alliance, (float)elapsed.TotalSeconds);
        }

        var hasResults = this.tracker.Results.Count > 0;
        var lootWindowOpen = LootReader.LootWindow().IsVisible;
        var shown = this.card.Update(new CardInputs(hasLoot, hasResults, lootWindowOpen, this.tracker.WaitingOnOthers, this.dutyDone, this.mainWindow.IsOpen, this.configuration.ResultsDuringDuty), elapsed);
        this.mainWindow.IsOpen = shown;
        if (this.card.Dismissal == Dismissal.CloseButton)
            Diagnostics.Event("card closed with its own button or Escape");
        else if (this.card.Dismissal == Dismissal.LootWindow)
            Diagnostics.Event("card hidden with the loot window");
        if (hasResults && !shown)
            this.tracker.ClearResults();
        Diagnostics.Tick(this.tracker, lootWindowOpen, this.dutyDone, shown);

        // The wake message can arrive a moment before the loot list fills, so only sleep after a quiet spell.
        this.idle = hasLoot || shown || lootWindowOpen ? TimeSpan.Zero : this.idle + elapsed;
        if (this.idle >= SleepAfter)
            this.Sleep();
    }

    private void OnLogMessage(ILogMessage message)
    {
        Diagnostics.Message(message, this.card.WasActive);
        if (message.LogMessageId is LootAddedMessage or CastLotMessage)
            this.Wake("loot message");
        if (message.LogMessageId is not (CastLotMessage or RollMessage or ObtainMessage)
            || message.SourceEntity is not { IsPlayer: true } who
            || !message.TryGetIntParameter(0, out var itemId))
        {
            return;
        }

        var player = new Player(who.Name.ToString(), who.HomeWorldId);
        if (message.LogMessageId == CastLotMessage)
            this.tracker.Acted(player, (uint)itemId);
        else if (message.LogMessageId == ObtainMessage)
            this.tracker.Won(player, (uint)itemId);
        else if (message.TryGetStringParameter(1, out var kind) && message.TryGetIntParameter(2, out var value))
            this.tracker.Rolled(player, (uint)itemId, kind.ToString(), value);
    }

    private void OnDutyCompleted(IDutyStateEventArgs args)
    {
        Diagnostics.Event("duty completed");
        this.dutyDone = true;
    }

    private void OnTerritoryChanged(uint territory)
    {
        Diagnostics.Event($"territory {territory}");
        this.dutyDone = false;
        this.tracker.Reset();
        LootReader.ForgetPlayers();
    }
}
