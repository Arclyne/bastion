using System;
using Bastion.Contracts.Sessions;
using CoreWCF;
using Xunit;

namespace Bastion.Server.Host.Tests;

public sealed class TestServiceBindings
{
    private const int SignalsBeforeGivingUp = 2;

    [Fact]
    public void CreateNotificationBinding_SilentClient_ClosesItAfterTheLongestSilence()
    {
        NetTcpBinding binding = ServiceBindings.CreateNotificationBinding();

        Assert.Equal(ConnectionSignal.LongestSilence, binding.ReceiveTimeout);
    }

    [Fact]
    public void CreateNotificationBinding_OneSignalLost_StillWaitsForTheNext()
    {
        TimeSpan twoSignals = SignalsBeforeGivingUp * ConnectionSignal.Interval;

        NetTcpBinding binding = ServiceBindings.CreateNotificationBinding();

        Assert.True(binding.ReceiveTimeout > twoSignals);
    }
}
