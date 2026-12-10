using System;
using Bastion.Contracts.Leaderboards;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeLeaderboardService : ILeaderboardService
{
    private const int SinglePageCount = 1;

    public FakeLeaderboardService()
    {
        PageAnswer = new LeaderboardPage
        {
            Entries = [],
            PageCount = SinglePageCount,
            OwnEntry = new LeaderboardEntry(),
        };
        EntriesAnswer = [];
    }

    public LeaderboardPage PageAnswer { get; set; }

    public LeaderboardEntry[] EntriesAnswer { get; set; }

    public Exception? Failure { get; set; }

    public string? ReceivedSessionToken { get; private set; }

    public LeaderboardSelection? ReceivedSelection { get; private set; }

    public LeaderboardSearchTerm? ReceivedSearchTerm { get; private set; }

    public LeaderboardPage ListLeaderboardPage(string? sessionToken, LeaderboardSelection? selection)
    {
        ReceivedSelection = selection;
        Receive(sessionToken);
        return PageAnswer;
    }

    public LeaderboardEntry[] SearchLeaderboardPlayers(string? sessionToken, LeaderboardSearchTerm? searchTerm)
    {
        ReceivedSearchTerm = searchTerm;
        Receive(sessionToken);
        return EntriesAnswer;
    }

    private void Receive(string? sessionToken)
    {
        ReceivedSessionToken = sessionToken;
        FakeFailure.ThrowIfSet(Failure);
    }
}
