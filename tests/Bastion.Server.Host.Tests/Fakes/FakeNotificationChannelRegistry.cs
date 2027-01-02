using System;
using Bastion.Contracts.Notifications;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeNotificationChannelRegistry : INotificationChannelRegistry
{
    public event EventHandler<PlayerDisconnectedEventArgs>? PlayerDisconnected;

    public bool RegisterChannel(PlayerSession session, INotificationCallback callback)
    {
        return true;
    }

    public void RaisePlayerDisconnected(int accountId)
    {
        var disconnection = new PlayerDisconnectedEventArgs(accountId);
        PlayerDisconnected?.Invoke(this, disconnection);
    }

    public void RaiseSessionClosed(int accountId)
    {
        var disconnection = new PlayerDisconnectedEventArgs(accountId)
        {
            IsSessionClosed = true,
        };
        PlayerDisconnected?.Invoke(this, disconnection);
    }

    public void RaisePlayingDeviceDisconnected(int accountId)
    {
        var disconnection = new PlayerDisconnectedEventArgs(accountId)
        {
            HasOtherDevices = true,
        };
        PlayerDisconnected?.Invoke(this, disconnection);
    }
}
