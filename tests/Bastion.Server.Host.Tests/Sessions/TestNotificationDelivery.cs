using System;
using System.Linq;
using Bastion.Contracts.Notifications.Matches;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Friends;
using Bastion.Server.Host.Sessions;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Host.Tests.Sessions;

public sealed class TestNotificationDelivery
{
    private const int PlayerAccountId = 4;
    private const string PlayerNickname = "marta_muros";
    private const int MatchId = 1076;
    private const byte OffererTurnOrder = 2;
    private const int OneDelivery = 1;
    private const int NoDisconnection = 0;
    private const int OneDisconnection = 1;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly int[] _playerOnly = [PlayerAccountId];
    private static readonly Type[] _rejectionOnly = [typeof(DrawRejectedNotification)];
    private static readonly Type[] _offerThenRejection =
    [
        typeof(DrawOfferedNotification),
        typeof(DrawRejectedNotification),
    ];

    private readonly ManualTaskScheduler _deliveryScheduler = new();
    private readonly FakeNotificationCallback _playerCallback = new();
    private readonly IFriendPresenceReporter _presenceReporter = Substitute.For<IFriendPresenceReporter>();
    private readonly ConnectedPlayer _player = new(PlayerAccountId, PlayerNickname);
    private readonly NotificationChannelRegistry _registry;
    private int _disconnectionCount;

    public TestNotificationDelivery()
    {
        var clock = new FixedTimeProvider(_now);
        _registry = new NotificationChannelRegistry(
            Substitute.For<IMatchmakingPool>(),
            _presenceReporter,
            clock,
            _deliveryScheduler);
        _registry.RegisterChannel(_player, _playerCallback);
        _registry.PlayerDisconnected += (_, _) => _disconnectionCount++;
    }

    [Fact]
    public void NotifyDrawRejected_DeliveryNotRunYet_ReturnsBeforeCallingChannel()
    {
        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.Empty(_playerCallback.ReceivedNotifications);
    }

    [Fact]
    public void NotifyDrawRejected_DeliveryRuns_SendsNotification()
    {
        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        _deliveryScheduler.RunQueued();

        Assert.Equal(_rejectionOnly, ListReceivedTypes());
    }

    [Fact]
    public void Notify_TwoNotificationsForSamePlayer_KeepsTheirOrder()
    {
        _registry.NotifyDrawOffered(MatchId, _playerOnly, OffererTurnOrder);
        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        _deliveryScheduler.RunQueued();

        Assert.Equal(_offerThenRejection, ListReceivedTypes());
    }

    [Fact]
    public void Notify_TwoNotificationsForSamePlayer_SchedulesOneDelivery()
    {
        _registry.NotifyDrawOffered(MatchId, _playerOnly, OffererTurnOrder);

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.Equal(OneDelivery, _deliveryScheduler.CountQueued());
    }

    [Fact]
    public void NotifyDrawRejected_ChannelFailsBeforeDeliveryRuns_KeepsCallerOutOfDisconnection()
    {
        _playerCallback.Failure = new CommunicationException();

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.Equal(NoDisconnection, _disconnectionCount);
    }

    [Fact]
    public void NotifyDrawRejected_ChannelFailsWhenDeliveryRuns_DisconnectsPlayer()
    {
        _playerCallback.Failure = new CommunicationException();
        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        _deliveryScheduler.RunQueued();

        Assert.Equal(OneDisconnection, _disconnectionCount);
    }

    [Fact]
    public void NotifyDrawRejected_UnexpectedChannelFailure_DisconnectsPlayer()
    {
        _playerCallback.Failure = new InvalidOperationException();
        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        _deliveryScheduler.RunQueued();

        Assert.False(_registry.HasNotificationChannel(PlayerAccountId));
    }

    [Fact]
    public void Notify_AfterChannelFailed_SendsNothingMore()
    {
        _playerCallback.Failure = new CommunicationException();
        _registry.NotifyDrawRejected(MatchId, _playerOnly);
        _deliveryScheduler.RunQueued();
        _playerCallback.Failure = null;

        _registry.NotifyDrawRejected(MatchId, _playerOnly);
        _deliveryScheduler.RunQueued();

        Assert.Empty(_playerCallback.ReceivedNotifications);
    }

    private Type?[] ListReceivedTypes()
    {
        return [.. _playerCallback.ReceivedNotifications.Select(notification => notification?.GetType())];
    }
}
