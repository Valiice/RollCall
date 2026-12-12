using System.Globalization;
using System.Text;
using Dalamud.Game.Chat;
using FFXIVClientStructs.FFXIV.Client.Game.Group;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using RollCall.Core;

namespace RollCall;

internal static unsafe class Diagnostics
{
    private const uint NotInZone = 0xE0000000;

    // Own file because dalamud.log stops at its size cap until the next game start.
    public static readonly string TracePath = Path.Combine(Services.PluginInterface.ConfigDirectory.FullName, "trace.log");

    private static string lastLoot = string.Empty;
    private static string lastRows = string.Empty;
    private static string lastRoster = string.Empty;
    private static string lastResults = string.Empty;
    private static IReadOnlyList<ItemStatus> lastItems = [];

    public static bool Enabled { get; set; }

    public static void Event(string what)
    {
        if (!Enabled)
            return;

        try
        {
            File.AppendAllText(TracePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {what}{Environment.NewLine}");
        }
        catch (IOException e)
        {
            Services.Log.Warning(e, "Could not write the RollCall trace");
        }
    }

    public static void Message(ILogMessage message, bool lootPending)
    {
        if (!Enabled)
            return;

        var data = message.GameData.ValueNullable;
        var kind = data?.LogKind.RowId ?? 0;
        var loot = kind is >= 61 and <= 65;
        var combat = kind is >= 40 and <= 60 and not 57;
        if (!loot && (!lootPending || combat))
            return;

        var text = new StringBuilder($"msg {message.LogMessageId} kind={kind} source={Entity(message.SourceEntity)} target={Entity(message.TargetEntity)} params=");
        for (var i = 0; i < message.ParameterCount; i++)
        {
            if (message.TryGetIntParameter(i, out var number))
                text.Append(CultureInfo.InvariantCulture, $"[{i}:{number}]");
            else if (message.TryGetStringParameter(i, out var str))
                text.Append(CultureInfo.InvariantCulture, $"[{i}:\"{str}\"]");
            else
                text.Append(CultureInfo.InvariantCulture, $"[{i}:?]");
        }

        text.Append(CultureInfo.InvariantCulture, $" template=\"{data?.Text}\"");
        Event(text.ToString());
    }

    public static void Tick(RollTracker tracker, bool lootWindowOpen, bool dutyDone, bool windowShown)
    {
        if (!Enabled)
            return;

        var loot = new StringBuilder();
        foreach (ref readonly var item in Loot.Instance()->Items)
        {
            if (item.ItemId != 0)
                loot.Append(CultureInfo.InvariantCulture, $"[chest {item.ChestObjectId:X} idx {item.ChestItemIndex} item {item.ItemId} x{item.ItemCount} state {item.RollState} result {item.RollResult} roll {item.RollValue} mode {item.LootMode} weekly {item.WeeklyLootItem} time~{MathF.Floor(item.Time / 10) * 10}/{item.MaxTime:F0}]");
        }

        loot.Append(CultureInfo.InvariantCulture, $" needGreed={lootWindowOpen} dutyDone={dutyDone} shown={windowShown}");
        Changed(ref lastLoot, "loot " + loot);

        var items = tracker.Items;
        foreach (var gone in lastItems.Where(old => items.All(i => (i.Chest, i.ItemId) != (old.Chest, old.ItemId))))
            Event(string.Create(CultureInfo.InvariantCulture, $"gone chest {gone.Chest:X} item {gone.ItemId} lastTime={gone.TimeLeft:F1} selfActed={gone.SelfActed} stillListed=[{Rows(gone)}]"));
        lastItems = items;

        Changed(ref lastRows, "rows " + string.Join(' ', items.Select(i => $"[chest {i.Chest:X} item {i.ItemId} selfActed={i.SelfActed} selfRoll={i.SelfRoll} missedStart={i.MissedStart}: {Rows(i)}]")));
        Changed(ref lastResults, "results " + string.Join(' ', tracker.Results.Select(r => $"[item {r.ItemId}: {Rolls(r)}]")));
        if (items.Count > 0)
            Changed(ref lastRoster, "roster " + Roster());
    }

    private static string Roster()
    {
        ref var group = ref GroupManager.Instance()->MainGroup;
        var text = new StringBuilder($"here={Services.ClientState.TerritoryType} memberCount={group.MemberCount} allianceFlags={group.AllianceFlags}");
        foreach (ref readonly var member in group.PartyMembers[..group.MemberCount])
            Member(text, "party", member);
        foreach (ref readonly var member in group.AllianceMembers)
        {
            if (member.ContentId != 0 || (member.Flags & 1) != 0)
                Member(text, "alliance", member);
        }

        return text.ToString();
    }

    private static void Member(StringBuilder text, string group, in PartyMember member) =>
        text.Append(CultureInfo.InvariantCulture, $" [{group} {member.NameString}@{member.HomeWorld} self={member.ContentId == Services.PlayerState.ContentId} hasContentId={member.ContentId != 0} inZone={member.EntityId != NotInZone} territory={member.TerritoryType} alive={member.CurrentHP > 0} job={member.ClassJob} lvl={member.Level} flags={member.Flags:X2}]");

    private static void Changed(ref string last, string now)
    {
        if (now == last)
            return;
        last = now;
        Event(now);
    }

    private static string Rows(ItemStatus item) => string.Join(", ", item.Rows.Select(r => $"{r.Player.Name}@{r.Player.World}={r.Label}"));

    private static string Rolls(ItemResult result) => string.Join(", ", result.Rolls.Select(r => r.Won ? $"{r.Name}={r.Text} won" : $"{r.Name}={r.Text}"));

    private static string Entity(ILogMessageEntity? entity) =>
        entity is null ? "null" : $"{entity.Name}@{entity.HomeWorldId}(player={entity.IsPlayer})";
}
