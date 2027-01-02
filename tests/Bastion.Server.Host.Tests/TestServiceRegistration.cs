using System;
using Bastion.Server.Host.Matches;
using Bastion.Server.Host.Matchmaking;
using Bastion.Server.Host.Rooms;
using Bastion.Server.Host.Sessions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Bastion.Server.Host.Tests;

public sealed class TestServiceRegistration
{
    [Theory]
    [InlineData(typeof(MatchmakingBackgroundService))]
    [InlineData(typeof(MatchConnectionWatcher))]
    [InlineData(typeof(MatchClockBackgroundService))]
    [InlineData(typeof(MatchClosureRetryBackgroundService))]
    [InlineData(typeof(RoomCleanupService))]
    [InlineData(typeof(RoomInvitationExpiryService))]
    [InlineData(typeof(RoomAbsenceReviewService))]
    [InlineData(typeof(RoomIdlenessReviewService))]
    [InlineData(typeof(SessionExpiryBackgroundService))]
    public void AddBastionHost_BackgroundTask_StartsWithTheServer(Type taskType)
    {
        var services = new ServiceCollection();

        services.AddBastionHost();

        Assert.Contains(
            services,
            service => service.ServiceType == typeof(IHostedService) && service.ImplementationType == taskType);
    }
}
