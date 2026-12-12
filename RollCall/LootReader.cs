using Dalamud.Game.NativeWrapper;
using FFXIVClientStructs.FFXIV.Client.Game.Group;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using RollCall.Core;

namespace RollCall;

// Every list returned here is a reused buffer, valid until the next call.
internal static unsafe class LootReader
{
    private const uint NoChest = 0xE0000000;

    private static readonly List<LootSlot> SlotBuffer = [];
    private static readonly List<Player> Party = [];
    private static readonly List<Player> Alliance = [];
    private static readonly Dictionary<ulong, Player> KnownPlayers = [];
    private static readonly Dictionary<(RollResult Kind, uint Value), string> SelfRollTexts = [];

    public static IReadOnlyList<LootSlot> Slots()
    {
        SlotBuffer.Clear();
        foreach (ref readonly var item in Loot.Instance()->Items)
        {
            if (item.ItemId == 0 || item.ChestObjectId is 0 or NoChest || item.RollResult is RollResult.Awarded or RollResult.Unknown)
                continue;

            var canStillRoll = item.RollResult == RollResult.UnAwarded
                && item.RollState is RollState.UpToNeed or RollState.UpToGreed or RollState.UpToPass;
            SlotBuffer.Add(new LootSlot(item.ChestObjectId, item.ItemId, item.Time, !canStillRoll, item.MaxTime, SelfRoll(item.RollResult, item.RollValue)));
        }

        return SlotBuffer;
    }

    public static (IReadOnlyList<Player> Party, IReadOnlyList<Player> Alliance) Roster()
    {
        ref var group = ref GroupManager.Instance()->MainGroup;
        var self = Services.PlayerState.ContentId;

        Party.Clear();
        foreach (ref readonly var member in group.PartyMembers[..group.MemberCount])
            Add(Party, member, self);

        Alliance.Clear();
        Alliance.AddRange(Party);
        foreach (ref readonly var member in group.AllianceMembers)
        {
            if ((member.Flags & 1) != 0)
                Add(Alliance, member, self);
        }

        return (Party, Alliance);
    }

    public static void ForgetPlayers() => KnownPlayers.Clear();

    public static AtkUnitBasePtr LootWindow() => Services.GameGui.GetAddonByName("NeedGreed");

    private static void Add(List<Player> roster, in PartyMember member, ulong self)
    {
        if (member.ContentId == 0 || member.ContentId == self)
            return;

        if (!KnownPlayers.TryGetValue(member.ContentId, out var player))
        {
            player = new Player(member.NameString, member.HomeWorld);
            if (player.Name.Length > 0)
                KnownPlayers[member.ContentId] = player;
        }

        roster.Add(player);
    }

    private static string SelfRoll(RollResult kind, uint value)
    {
        if (kind is not (RollResult.Needed or RollResult.Greeded))
            return string.Empty;

        if (!SelfRollTexts.TryGetValue((kind, value), out var text))
            SelfRollTexts[(kind, value)] = text = kind == RollResult.Needed ? $"Need {value}" : $"Greed {value}";
        return text;
    }
}
