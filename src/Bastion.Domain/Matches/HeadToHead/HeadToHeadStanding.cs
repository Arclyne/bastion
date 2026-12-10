namespace Bastion.Domain.Matches.HeadToHead;

public sealed record HeadToHeadStanding
{
    public HeadToHeadStanding(ParticipationResult result, byte? placement)
    {
        Result = result;
        Placement = placement;
    }

    public ParticipationResult Result { get; }

    public byte? Placement { get; }
}
