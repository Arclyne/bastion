using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Notifications;
using Bastion.Contracts.Matchmaking;

namespace Bastion.Client.Networking.Matchmaking;

public sealed class MatchmakingClient : IMatchmakingClient
{
    private readonly IServiceChannel<IMatchmakingService> _channel;
    private readonly INotificationClient _notificationClient;

    public MatchmakingClient(IServiceChannel<IMatchmakingService> channel, INotificationClient notificationClient)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(notificationClient);

        _channel = channel;
        _notificationClient = notificationClient;
    }

    public event EventHandler<MatchFoundEventArgs>? MatchFound
    {
        add => _notificationClient.MatchFound += value;
        remove => _notificationClient.MatchFound -= value;
    }

    public event EventHandler<PresenceRequestedEventArgs>? PresenceRequested
    {
        add => _notificationClient.PresenceRequested += value;
        remove => _notificationClient.PresenceRequested -= value;
    }

    public event EventHandler<SearchEndedEventArgs>? SearchEnded
    {
        add => _notificationClient.SearchEnded += value;
        remove => _notificationClient.SearchEnded -= value;
    }

    public event EventHandler? Disconnected
    {
        add => _notificationClient.Disconnected += value;
        remove => _notificationClient.Disconnected -= value;
    }

    public void StartSearch(string sessionToken, RankedSearchChoice choice)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(choice);

        SearchOptions options = ToOptions(choice);
        Action<IMatchmakingService> startSearch = service => service.StartSearch(sessionToken, options);
        Call(startSearch);
    }

    public void CancelSearch(string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Action<IMatchmakingService> cancelSearch = service => service.CancelSearch(sessionToken);
        Call(cancelSearch);
    }

    public void ConfirmPresence(string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Action<IMatchmakingService> confirmPresence = service => service.ConfirmPresence(sessionToken);
        Call(confirmPresence);
    }

    private void Call(Action<IMatchmakingService> operation)
    {
        try
        {
            _channel.Call(operation);
        }
        catch (CommunicationException ex)
        {
            throw ToServiceCallException(ex);
        }
        catch (TimeoutException ex)
        {
            throw ToServiceCallException(ex);
        }
    }

    private static Exception ToServiceCallException(Exception cause)
    {
        if (cause is FaultException<SearchRejectedFault> rejected)
        {
            SearchRejection rejection = ToRejection(rejected.Detail.Reason);
            return new SearchRejectedException(rejection, cause);
        }

        return ServiceFailureTranslator.ToServiceCallException(cause);
    }

    private static SearchOptions ToOptions(RankedSearchChoice choice)
    {
        return new SearchOptions
        {
            GameMode = ToSearchGameMode(choice.GameMode),
            ClockMinutes = choice.ClockMinutes,
        };
    }

    private static SearchGameMode ToSearchGameMode(RankedGameMode gameMode)
    {
        switch (gameMode)
        {
            case RankedGameMode.Classic:
                return SearchGameMode.Classic;
            case RankedGameMode.FourPlayers:
                return SearchGameMode.FourPlayers;
            case RankedGameMode.Quick:
                return SearchGameMode.Quick;
            default:
                throw new ArgumentOutOfRangeException(nameof(gameMode), gameMode, "Unsupported ranked game mode.");
        }
    }

    private static SearchRejection ToRejection(SearchRejectionReason reason)
    {
        switch (reason)
        {
            case SearchRejectionReason.NotificationsUnavailable:
                return SearchRejection.NotificationsUnavailable;
            case SearchRejectionReason.UnfinishedMatch:
                return SearchRejection.UnfinishedMatch;
            case SearchRejectionReason.InRoom:
                return SearchRejection.InRoom;
            case SearchRejectionReason.GuestAccount:
                return SearchRejection.GuestAccount;
            case SearchRejectionReason.InvalidOptions:
                return SearchRejection.InvalidChoice;
            default:
                throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported search rejection reason.");
        }
    }
}
