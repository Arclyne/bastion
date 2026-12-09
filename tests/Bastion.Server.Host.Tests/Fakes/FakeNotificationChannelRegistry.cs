using System;
using Bastion.Contracts.Notifications;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeNotificationChannelRegistry : INotificationChannelRegistry
{
    public event EventHandler<PlayerDisconnectedEventArgs>? PlayerDisconnected
    {
        add
        {
        }

        remove
        {
        }
    }

    public void RegisterChannel(ConnectedPlayer player, INotificationCallback callback)
    {
    }
}
