using Bastion.Contracts.Notifications;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Host.Sessions;

public interface IPlayerConnector
{
    void Connect(PlayerSession session, INotificationCallback callback);
}
