namespace Bastion.Domain.Matches;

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
