using System;
using System.Data.Common;
using Bastion.Contracts.Notifications;
using Bastion.Server.Application.Friends.Presence;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Host.Sessions;

public sealed class PlayerConnector : IPlayerConnector
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(PlayerConnector));

    private readonly INotificationChannelRegistry _channelRegistry;
    private readonly ISessionVerifier _sessionVerifier;
    private readonly ISessionChannelCloser _sessionChannelCloser;
    private readonly IFriendPresenceService _presenceService;

    public PlayerConnector(
        INotificationChannelRegistry channelRegistry,
        ISessionVerifier sessionVerifier,
        ISessionChannelCloser sessionChannelCloser,
        IFriendPresenceService presenceService)
    {
        ArgumentNullException.ThrowIfNull(channelRegistry);
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(sessionChannelCloser);
        ArgumentNullException.ThrowIfNull(presenceService);

        _channelRegistry = channelRegistry;
        _sessionVerifier = sessionVerifier;
        _sessionChannelCloser = sessionChannelCloser;
        _presenceService = presenceService;
    }

    public void Connect(PlayerSession session, INotificationCallback callback)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(callback);

        bool isRegistered = _channelRegistry.RegisterChannel(session, callback);
        RequireOpenSession(session);
        if (isRegistered)
        {
            ReportConnected(session.AccountId);
        }
    }

    private void RequireOpenSession(PlayerSession session)
    {
        if (_sessionVerifier.IsSessionOpen(session.SessionId))
        {
            return;
        }

        _logger.Warn(
            "The session was closed while its notifications were connecting. " +
            $"AccountId={session.AccountId}; SessionId={session.SessionId}");
        _sessionChannelCloser.CloseSessionChannels([session.SessionId]);
        throw new InvalidSessionException();
    }

    private void ReportConnected(int accountId)
    {
        try
        {
            _presenceService.ReportConnected(accountId);
        }
        catch (DbException ex)
        {
            _logger.Error($"The friends of a connected player could not be told. AccountId={accountId}", ex);
        }
    }
}
