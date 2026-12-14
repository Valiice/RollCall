namespace RollCall.Core;

public readonly record struct Player(string Name, ushort World);

public readonly record struct LootSlot(uint Chest, uint ItemId, float TimeLeft, bool SelfActed, float MaxTime = 300f, string SelfRoll = "");

public enum Label
{
    Idle,
    Waiting,
    Present,
}

public readonly record struct Row(Player Player, Label Label);

public sealed record ItemStatus(uint Chest, uint ItemId, float TimeLeft, float MaxTime, bool SelfActed, bool MissedStart, IReadOnlyList<Row> Rows, string SelfRoll = "")
{
    public float TimeLeft { get; set; } = TimeLeft;
}

public readonly record struct Roll(string Name, string Text, bool Won);

public sealed record ItemResult(uint ItemId, IReadOnlyList<Roll> Rolls, float Until);

public sealed class RollTracker
{
    private const float TimedOutBelow = 1f;
    private const float LateAfter = 5f;
    private const string NoRoll = "no roll";

    private readonly List<(Player Who, uint ItemId)> pending = [];
    private readonly Dictionary<(uint Chest, uint ItemId), HashSet<Player>> acted = [];
    private readonly Dictionary<(uint Chest, uint ItemId), HashSet<Player>> activeDuring = [];
    private readonly Dictionary<uint, HashSet<Player>> chestActors = [];
    private readonly HashSet<(uint Chest, uint ItemId)> late = [];
    private readonly HashSet<Player> idlers = [];
    private readonly Dictionary<uint, List<(Player Who, string Kind, int Value)>> rolls = [];
    private readonly List<ItemResult> results = [];
    private readonly List<Player> lastParty = [];
    private readonly List<Player> lastAlliance = [];
    private float clock;
    private Dictionary<(uint Chest, uint ItemId), ItemStatus> seen = [];

    public IReadOnlyList<ItemStatus> Items { get; private set; } = [];

    public IReadOnlyList<ItemResult> Results => this.results;

    public bool WaitingOnOthers { get; private set; }

    public int Blockers { get; private set; }

    public float ResultSeconds { get; set; } = 30f;

    public void Acted(Player who, uint itemId)
    {
        this.pending.Add((who, itemId));
        this.idlers.Remove(who);
    }

    public void Rolled(Player who, uint itemId, string kind, int value)
    {
        if (!this.Tracks(itemId))
            return;
        if (!this.rolls.TryGetValue(itemId, out var batch))
            this.rolls[itemId] = batch = [];
        batch.Add((who, kind, value));
    }

    // The game announces every roll and then the winner in one burst, so the winner closes the batch.
    // An item that times out with nobody rolling goes to a player with no roll announced at all.
    public void Won(Player who, uint itemId)
    {
        if ((!this.rolls.Remove(itemId, out var batch) && !this.Tracks(itemId)) || this.ResultSeconds <= 0)
            return;
        IEnumerable<Roll> ranked = batch is null
            ? [new Roll(who.Name, NoRoll, true)]
            : batch
                .OrderByDescending(r => r.Who == who)
                .ThenByDescending(r => r.Value)
                .Select(r => new Roll(r.Who.Name, $"{r.Kind} {r.Value}", r.Who == who));
        this.results.Add(new ItemResult(itemId, [.. ranked], this.clock + this.ResultSeconds));
    }

    public void ClearResults() => this.results.Clear();

    public void Reset()
    {
        this.rolls.Clear();
        this.results.Clear();
        this.lastParty.Clear();
        this.lastAlliance.Clear();
        this.pending.Clear();
        this.acted.Clear();
        this.activeDuring.Clear();
        this.chestActors.Clear();
        this.late.Clear();
        this.idlers.Clear();
        this.seen = [];
        this.Items = [];
        this.WaitingOnOthers = false;
        this.Blockers = 0;
    }

    public void Update(IReadOnlyList<LootSlot> slots, IReadOnlyList<Player> party, IReadOnlyList<Player> alliance, float elapsed = 0)
    {
        this.clock += elapsed;
        for (var i = this.results.Count - 1; i >= 0; i--)
        {
            if (this.results[i].Until <= this.clock)
                this.results.RemoveAt(i);
        }

        if (this.pending.Count == 0 && this.Unchanged(slots, party, alliance))
        {
            for (var i = 0; i < slots.Count; i++)
                this.seen[(slots[i].Chest, slots[i].ItemId)].TimeLeft = slots[i].TimeLeft;
            return;
        }

        Remember(this.lastParty, party);
        Remember(this.lastAlliance, alliance);

        var times = this.seen.ToDictionary(s => s.Key, s => s.Value.TimeLeft);
        foreach (var slot in slots)
        {
            var key = (slot.Chest, slot.ItemId);
            if (!this.seen.ContainsKey(key) && slot.MaxTime - slot.TimeLeft > LateAfter)
                this.late.Add(key);
            times[key] = slot.TimeLeft;
        }

        // The message carries no chest, so an action goes to the oldest pending copy of the item this player has not acted on.
        foreach (var (who, itemId) in this.pending)
        {
            foreach (var key in times.Keys)
                Set(this.activeDuring, key).Add(who);

            var copies = times.Keys.Where(k => k.ItemId == itemId && !Set(this.acted, k).Contains(who)).OrderBy(k => times[k]).ToList();
            if (copies.Count == 0)
                continue;
            Set(this.acted, copies[0]).Add(who);
            Set(this.chestActors, copies[0].Chest).Add(who);
        }

        this.pending.Clear();

        foreach (var (key, gone) in this.seen)
        {
            if (slots.Any(s => (s.Chest, s.ItemId) == key))
                continue;

            if (gone.TimeLeft <= TimedOutBelow && !this.late.Contains(key))
                this.idlers.UnionWith(gone.Rows.Select(r => r.Player).Where(p => !Set(this.activeDuring, key).Contains(p)));
            this.acted.Remove(key);
            this.activeDuring.Remove(key);
            this.late.Remove(key);
        }

        foreach (var chest in this.chestActors.Keys.Where(c => slots.All(s => s.Chest != c)).ToList())
            this.chestActors.Remove(chest);

        this.seen = slots
            .GroupBy(s => (s.Chest, s.ItemId))
            .ToDictionary(g => g.Key, g => new ItemStatus(g.Key.Chest, g.Key.ItemId, g.First().TimeLeft, g.First().MaxTime, g.All(s => s.SelfActed), this.late.Contains(g.Key), this.Rows(g.Key.Chest, g.Key.ItemId, party, alliance), g.First().SelfRoll));
        this.Items = [.. this.seen.Values];
        this.Blockers = this.Items.SelectMany(i => i.Rows).Select(r => r.Player).Distinct().Count();
        this.WaitingOnOthers = slots.Count > 0 && party.Count > 0 && slots.All(s => s.SelfActed);
    }

    // Only the timers move on most updates, so the rows are rebuilt just when loot, actions or the roster changed.
    private bool Unchanged(IReadOnlyList<LootSlot> slots, IReadOnlyList<Player> party, IReadOnlyList<Player> alliance)
    {
        if (slots.Count != this.seen.Count || !Same(this.lastParty, party) || !Same(this.lastAlliance, alliance))
            return false;

        for (var i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            if (!this.seen.TryGetValue((slot.Chest, slot.ItemId), out var item) || item.SelfActed != slot.SelfActed || item.SelfRoll != slot.SelfRoll)
                return false;
        }

        return true;
    }

    private static bool Same(List<Player> last, IReadOnlyList<Player> now)
    {
        if (last.Count != now.Count)
            return false;

        for (var i = 0; i < now.Count; i++)
        {
            if (last[i] != now[i])
                return false;
        }

        return true;
    }

    private static void Remember(List<Player> last, IReadOnlyList<Player> now)
    {
        last.Clear();
        last.AddRange(now);
    }

    private bool Tracks(uint itemId) => this.seen.Keys.Any(k => k.ItemId == itemId);

    private List<Row> Rows(uint chest, uint itemId, IReadOnlyList<Player> party, IReadOnlyList<Player> alliance)
    {
        this.acted.TryGetValue((chest, itemId), out var actors);
        var wide = actors is not null && actors.Any(p => !party.Contains(p) && alliance.Contains(p));
        return [.. (wide ? alliance : party)
            .Where(p => actors is null || !actors.Contains(p))
            .Select(p => new Row(p, this.LabelFor(p, chest)))
            .OrderBy(r => r.Label)];
    }

    private static HashSet<Player> Set<TKey>(Dictionary<TKey, HashSet<Player>> sets, TKey key)
        where TKey : notnull
    {
        if (!sets.TryGetValue(key, out var set))
            sets[key] = set = [];
        return set;
    }

    private Label LabelFor(Player p, uint chest)
    {
        if (this.chestActors.TryGetValue(chest, out var present) && present.Contains(p))
            return Label.Present;
        return this.idlers.Contains(p) ? Label.Idle : Label.Waiting;
    }
}
