using System;
using Bastion.Client.Networking.Notifications.Matchmaking;

namespace Bastion.Client.Networking.Matchmaking;

public interface IMatchmakingClient
{
    event EventHandler<MatchFoundEventArgs>? MatchFound;

    event EventHandler<PresenceRequestedEventArgs>? PresenceRequested;

    event EventHandler<SearchEndedEventArgs>? SearchEnded;

    event EventHandler? MatchTakenOver;

    event EventHandler? Disconnected;

    void StartSearch(string sessionToken, RankedSearchChoice choice);

    void CancelSearch(string sessionToken);

    void ConfirmPresence(string sessionToken);
}
