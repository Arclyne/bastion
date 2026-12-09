using System;
using Bastion.Contracts.Leaderboards;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeLeaderboardService : ILeaderboardService
{
    public Exception? Failure { get; set; }

    public LeaderboardPage ListLeaderboardPage(string? sessionToken, LeaderboardSelection? selection)
    {
        ThrowFailureIfSet();
        return new LeaderboardPage();
    }

    public LeaderboardEntry[] SearchLeaderboardPlayers(string? sessionToken, LeaderboardSearchTerm? searchTerm)
    {
        ThrowFailureIfSet();
        return [];
    }

    private void ThrowFailureIfSet()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
