using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using RollCall.Core;
using Item = Lumina.Excel.Sheets.Item;

namespace RollCall.Windows;

public class MainWindow : Window
{
    private const string Title = "ROLL CALL";
    private const float MinWidth = 260;
    private const float IconSize = 32;
    private const float LowTime = 30;
    private const float ItemGap = 4;
    private const float DockGap = 8;
    private const float SliderWidth = 120;
    private const int MaxResultSeconds = 120;
    private const float NoticeWidth = 300;

    private static readonly (Vector4 Color, string Text, string Hint) Unknown =
        (Theme.Muted, "unknown", "RollCall started after this item appeared, so it may have missed this player's roll or pass.");

    private readonly Dictionary<uint, (string Name, uint Icon)> itemInfo = [];
    private readonly Dictionary<int, string> timeTexts = [];
    private readonly RollTracker tracker;
    private readonly Configuration configuration;

    private int blockers;
    private string blockersText = string.Empty;

    public MainWindow(RollTracker tracker, Configuration configuration)
        : base("RollCall###RollCallMain", Theme.CardFlags)
    {
        this.tracker = tracker;
        this.configuration = configuration;
        this.SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(MinWidth, 0), MaximumSize = new Vector2(float.MaxValue) };
    }

    public bool ShowSettings { get; set; }

    public override void PreDraw()
    {
        this.Position = null;
        var addon = LootReader.LootWindow();
        if (addon.IsVisible)
        {
            this.Position = new Vector2(addon.X + addon.ScaledWidth + DockGap, addon.Y);
            this.PositionCondition = ImGuiCond.Always;
        }

        Theme.PushWindow();
    }

    public override void PostDraw() => Theme.PopWindow();

    public override void Draw()
    {
        var open = this.IsOpen;
        if (Theme.Header(Title, ref open, "Hide until the loot window opens again. /rollcall brings it back.", this.configuration.ShowHeaderLinks))
            this.ShowSettings = !this.ShowSettings;
        this.IsOpen = open;

        if (this.ShowSettings)
            this.DrawSettings();

        if (!this.configuration.DiscordNoticeDismissed)
        {
            DiscordNotice.Draw(
                this.configuration,
                "We now have a Discord!",
                "Help, ideas and release news for all of Vali's plugins.",
                "Join",
                NoticeWidth * ImGuiHelpers.GlobalScale,
                markNew: false);
        }

        var items = this.tracker.Items;
        var results = this.tracker.Results;
        if (items.Count == 0 && results.Count == 0)
        {
            ImGui.TextColored(Theme.Muted, "No loot pending.");
            return;
        }

        this.DrawBlockers();
        foreach (var item in items)
            this.DrawItem(item);
        foreach (var result in results)
            this.DrawResult(result);
    }

    private void DrawSettings()
    {
        using var colors = Theme.ControlColors();
        using var style = Theme.ControlStyle();
        var trace = this.configuration.DebugTrace;
        if (ImGui.Checkbox("Debug trace", ref trace))
        {
            this.configuration.DebugTrace = Diagnostics.Enabled = trace;
            this.configuration.Save();
            Diagnostics.Event("trace enabled");
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"Records loot, rolls and party state for troubleshooting.{Environment.NewLine}{Diagnostics.TracePath}");

        var seconds = this.configuration.ResultSeconds;
        ImGui.SetNextItemWidth(SliderWidth * ImGuiHelpers.GlobalScale);
        if (ImGui.SliderInt("Keep awarded items (seconds)", ref seconds, 0, MaxResultSeconds))
        {
            this.configuration.ResultSeconds = seconds;
            this.tracker.ResultSeconds = seconds;
        }

        if (ImGui.IsItemDeactivatedAfterEdit())
            this.configuration.Save();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("How long an awarded item and its rolls stay on the card. 0 turns it off.");

        var duringDuty = this.configuration.ResultsDuringDuty;
        if (ImGui.Checkbox("Show awarded items during the duty", ref duringDuty))
        {
            this.configuration.ResultsDuringDuty = duringDuty;
            this.configuration.Save();
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Off: awarded items only open the card after the duty is complete. On: they also open it mid duty.");

        var showLinks = this.configuration.ShowHeaderLinks;
        if (ImGui.Checkbox("Show Support and Discord buttons", ref showLinks))
        {
            this.configuration.ShowHeaderLinks = showLinks;
            this.configuration.Save();
        }
    }

    private void DrawBlockers()
    {
        if (this.tracker.Blockers == 0)
            return;

        if (this.tracker.Blockers != this.blockers)
        {
            this.blockers = this.tracker.Blockers;
            this.blockersText = $"waiting on {this.blockers}";
        }

        Theme.Pill(this.blockersText, Theme.Amber, "Players who still have to roll or pass on something.");
    }

    private void DrawItem(ItemStatus item)
    {
        var low = item.TimeLeft <= LowTime;
        this.DrawTitle(item.ItemId, this.TimeText(item.TimeLeft), low ? Theme.Red : Theme.Muted);
        Theme.Bar(item.MaxTime > 0 ? item.TimeLeft / item.MaxTime : 0, low ? Theme.Red : Theme.Amber);

        if (!item.SelfActed)
            PillRow("you", Theme.Amber, "You have not rolled or passed on this yet.", "You");
        else if (item.SelfRoll.Length > 0)
            PillRow(item.SelfRoll, Theme.Green, "Your roll. Other rolls show once the item is awarded.", "You");

        if (item.SelfActed && item.Rows.Count == 0)
            Theme.Pill("all done", Theme.Green, "Everyone has rolled or passed. The item should resolve any moment.");

        foreach (var row in item.Rows)
        {
            var (color, text, hint) = item.MissedStart ? Unknown : Describe(row.Label);
            PillRow(text, color, hint, row.Player.Name);
        }
    }

    private void DrawResult(ItemResult result)
    {
        this.DrawTitle(result.ItemId, "awarded", Theme.Muted);
        foreach (var roll in result.Rolls)
            PillRow(roll.Text, roll.Won ? Theme.Green : Theme.Muted, roll.Won ? "Won the item." : "Rolled but did not win.", roll.Name);
    }

    private void DrawTitle(uint itemId, string subtitle, Vector4 subtitleColor)
    {
        if (!this.itemInfo.TryGetValue(itemId, out var info))
        {
            var row = Services.DataManager.GetExcelSheet<Item>().GetRowOrDefault(itemId);
            this.itemInfo[itemId] = info = row is { } found ? (found.Name.ToString(), found.Icon) : ($"Item {itemId}", 0u);
        }

        ImGui.Dummy(new Vector2(0, ItemGap * ImGuiHelpers.GlobalScale));
        if (info.Icon != 0)
        {
            var icon = Services.TextureProvider.GetFromGameIcon(new GameIconLookup(info.Icon)).GetWrapOrEmpty();
            ImGui.Image(icon.Handle, new Vector2(IconSize * ImGuiHelpers.GlobalScale));
            ImGui.SameLine();
        }

        using var group = ImRaii.Group();
        ImGui.TextColored(Theme.Bright, info.Name);
        ImGui.TextColored(subtitleColor, subtitle);
    }

    private string TimeText(float timeLeft)
    {
        var seconds = (int)Math.Max(timeLeft, 0);
        if (!this.timeTexts.TryGetValue(seconds, out var text))
            this.timeTexts[seconds] = text = $"{TimeSpan.FromSeconds(seconds):m\\:ss} left";
        return text;
    }

    private static void PillRow(string text, Vector4 color, string hint, string name)
    {
        Theme.Pill(text, color, hint);
        ImGui.SameLine();
        ImGui.TextColored(Theme.Bright, name);
    }

    private static (Vector4 Color, string Text, string Hint) Describe(Label label) => label switch
    {
        Label.Idle => (Theme.Red, "idle", "Did nothing for the full timer of an earlier item and has not touched this chest."),
        Label.Waiting => (Theme.Amber, "waiting", "Has not rolled or passed on anything in this chest."),
        _ => (Theme.Blue, "deciding", "Rolled or passed on another item in this chest, but not on this one yet."),
    };
}
