using System;
using Bastion.Domain.Matchmaking;
using Xunit;

namespace Bastion.Domain.Tests.Matchmaking;

public sealed class TestMatchmakingPolicy
{
    private static readonly TimeSpan _oneTick = TimeSpan.FromTicks(1);

    [Fact]
    public void GetEloWindow_JustBeforeGrowthInterval_KeepsInitialWindow()
    {
        TimeSpan waitingTime = MatchmakingPolicy.EloWindowGrowthInterval - _oneTick;

        int eloWindow = MatchmakingPolicy.GetEloWindow(waitingTime);

        Assert.Equal(MatchmakingPolicy.InitialEloWindow, eloWindow);
    }

    [Fact]
    public void GetEloWindow_OneGrowthInterval_WidensOnce()
    {
        int eloWindow = MatchmakingPolicy.GetEloWindow(MatchmakingPolicy.EloWindowGrowthInterval);

        const int WidenedWindow = MatchmakingPolicy.InitialEloWindow + MatchmakingPolicy.EloWindowGrowth;
        Assert.Equal(WidenedWindow, eloWindow);
    }
}
