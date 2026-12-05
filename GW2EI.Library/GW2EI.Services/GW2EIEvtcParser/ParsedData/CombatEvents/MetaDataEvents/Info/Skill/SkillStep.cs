using static GW2EIEvtcParser.ArcDPSEnums;

namespace GW2EIEvtcParser.ParsedData;

public class SkillStep
{
    internal readonly SkillAnimation Animation;
    public readonly byte Type;
    public readonly int Index;
    public readonly uint Flags;
    public IReadOnlyList<int> FlagsAsBits => ParserHelper.GetIndividualFlagsAsBits(Flags);
    public readonly int ActionDuration;
    public readonly int MoveDuration;

    public int Duration => Math.Max(ActionDuration, MoveDuration); // technically also distinguishable by type
    public bool IsLoopStart => (Flags & (uint)SkillStepFlags.LoopStart) > 0;
    public bool IsLoopEnd => (Flags & (uint)SkillStepFlags.LoopEnd) > 0;

    private const int MovementFlagCheckMask1 = (1 << 6) | (1 << 7);
    private const int MovementFlagCheckMask2 = (1 << 4) | (1 << 5) | (1 << 6);

    public bool HasMaybeDistanceBasedMovement => MoveDuration > 0 && ((Flags & MovementFlagCheckMask1) == MovementFlagCheckMask1 ||
            (Flags & MovementFlagCheckMask2) == MovementFlagCheckMask2);


    internal SkillStep(CombatItem evtcItem, SkillAnimation animation)
    {
        Animation = animation;
        Index = evtcItem.Value;

        var data = new byte[9];
        BitConverter.TryWriteBytes(data.AsSpan(), evtcItem.SrcAgent);
        data[8] = BitConverter.GetBytes(evtcItem.DstAgent)[7];

        Type = data[0];
        Flags = BitConverter.ToUInt32(data.AsSpan()[5..]);
        Index = evtcItem.Value;
        ActionDuration = evtcItem.BuffDmg;
        MoveDuration = BitConverter.ToInt32(BitConverter.GetBytes(evtcItem.OverstackValue));
    }

    public static bool IsUnderwater(CombatItem evtcItem)
    {
        return evtcItem.IFFByte != 0;
    }
}
