using System;
using Bastion.Contracts.Notifications;
using Bastion.Contracts.Sessions;
using Bastion.Server.Application.Sessions;
using CoreWCF;

namespace Bastion.Server.Host.Sessions;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class SessionService : ISessionService
{
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IPlayerConnector _playerConnector;
    private readonly TimeProvider _timeProvider;

    public SessionService(
        ISessionVerifier sessionVerifier,
        IPlayerConnector playerConnector,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(playerConnector);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _sessionVerifier = sessionVerifier;
        _playerConnector = playerConnector;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public void KeepAlive()
    {
    }

    /// <inheritdoc/>
    public void Subscribe(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Action subscribe = () => ConnectPlayer(token);
        TranslateSessionFailures(subscribe);
    }

    private void ConnectPlayer(string token)
    {
        DateTime now = _timeProvider.GetUtcNow().UtcDateTime;
        PlayerSession session = _sessionVerifier.VerifySession(token, now);
        INotificationCallback callback = OperationContext.Current.GetCallbackChannel<INotificationCallback>();
        _playerConnector.Connect(session, callback);
    }

    private static void TranslateSessionFailures(Action operation)
    {
        try
        {
            operation();
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
    }
}
