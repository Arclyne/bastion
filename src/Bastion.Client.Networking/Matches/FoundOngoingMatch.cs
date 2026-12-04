namespace Bastion.Client.Networking.Matches;

public sealed record FoundOngoingMatch
{
    public static FoundOngoingMatch None { get; } = new();

    public RejoinedMatch? Match { get; init; }
}
