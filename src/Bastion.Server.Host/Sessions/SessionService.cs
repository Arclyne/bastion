using System;
using System.Data.Common;
using Bastion.Contracts.Notifications;
using Bastion.Contracts.Sessions;
using Bastion.Server.Application.Sessions;
using CoreWCF;
using log4net;

namespace Bastion.Server.Host.Sessions;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class SessionService : ISessionService
{
    private const string ServerFailureReason = "The server could not open the notification channel.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(SessionService));

    private readonly ISessionVerifier _sessionVerifier;
    private readonly INotificationChannelRegistry _channelRegistry;
    private readonly TimeProvider _timeProvider;

    public SessionService(
        ISessionVerifier sessionVerifier,
        INotificationChannelRegistry channelRegistry,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(channelRegistry);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _sessionVerifier = sessionVerifier;
        _channelRegistry = channelRegistry;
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
        Action subscribe = () => SubscribeThroughApplication(token);
        TranslateSessionFailures(nameof(Subscribe), subscribe);
    }

    private void SubscribeThroughApplication(string token)
    {
        DateTime now = _timeProvider.GetUtcNow().UtcDateTime;
        ConnectedPlayer player = _sessionVerifier.Verify(token, now);
        INotificationCallback callback = OperationContext.Current.GetCallbackChannel<INotificationCallback>();
        _channelRegistry.RegisterChannel(player, callback);
    }

    private static void TranslateSessionFailures(string operationName, Action operation)
    {
        try
        {
            operation();
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
        catch (DbException ex)
        {
            _logger.Error($"A database command failed. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }
}
