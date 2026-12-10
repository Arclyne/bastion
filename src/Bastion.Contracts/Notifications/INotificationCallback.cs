using System.ServiceModel;

namespace Bastion.Contracts.Notifications;

/// <summary>
/// Tells a player what happens in the game while they are not asking: moves, messages, invitations and the like. The
/// player subscribes with <see cref="Sessions.ISessionService.Subscribe"/>.
/// </summary>
[ServiceContract]
public interface INotificationCallback
{
    /// <summary>
    /// Tells the player about one event. The call is one-way, so the game goes on without waiting for the player.
    /// </summary>
    /// <param name="notification">The notification, of one of the types that <see cref="Notification"/> knows.</param>
    [OperationContract(IsOneWay = true)]
    void Notify(Notification? notification);
}
