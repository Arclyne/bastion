namespace Bastion.Client.Networking.Matches.Connection;

public sealed record FoundOngoingMatch
{
    private const int NoMatchId = 0;

    public static FoundOngoingMatch None { get; } = new();

    public RejoinedMatch? Match { get; init; }

    public int MissedMatchId { get; init; }

    public bool HasMissedMatch => MissedMatchId != NoMatchId;
}
