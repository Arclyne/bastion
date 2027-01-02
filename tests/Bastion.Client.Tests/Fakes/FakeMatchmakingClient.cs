using System;
using System.Collections.Generic;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications.Matchmaking;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeMatchmakingClient : IMatchmakingClient
{
    private const int FoundMatchId = 12;
    private const byte ClassicBoardSize = 9;
    private const byte ClassicWallsPerPlayer = 10;
    private const byte ClockMinutes = 5;

    private static readonly FoundMatchFormat _classicFormat = new(
        ClassicBoardSize,
        ClassicWallsPerPlayer,
        ClockMinutes);

    public Exception? StartSearchFailure { get; set; }

    public Action? StartSearchArrived { get; set; }

    public Exception? CancelSearchFailure { get; set; }

    public Action? CancelSearchArrived { get; set; }

    public Exception? ConfirmPresenceFailure { get; set; }

    public Action? ConfirmPresenceArrived { get; set; }

    public IReadOnlyList<FoundMatchParticipant>? ParticipantsFoundDuringStart { get; set; }

    public RankedSearchChoice? StartedChoice { get; private set; }

    public int StartSearchCount { get; private set; }

    public int CancelSearchCount { get; private set; }

    public int ConfirmPresenceCount { get; private set; }

    public event EventHandler<MatchFoundEventArgs>? MatchFound;

    public event EventHandler<PresenceRequestedEventArgs>? PresenceRequested;

    public event EventHandler<SearchEndedEventArgs>? SearchEnded;

    public event EventHandler? MatchTakenOver;

    public event EventHandler? Disconnected;

    public void StartSearch(string sessionToken, RankedSearchChoice choice)
    {
        StartSearchCount++;
        StartedChoice = choice;
        StartSearchArrived?.Invoke();
        if (ParticipantsFoundDuringStart is not null)
        {
            RaiseMatchFound(ParticipantsFoundDuringStart);
        }

        if (StartSearchFailure is not null)
        {
            throw StartSearchFailure;
        }
    }

    public void CancelSearch(string sessionToken)
    {
        CancelSearchCount++;
        CancelSearchArrived?.Invoke();
        if (CancelSearchFailure is not null)
        {
            throw CancelSearchFailure;
        }
    }

    public void ConfirmPresence(string sessionToken)
    {
        ConfirmPresenceCount++;
        ConfirmPresenceArrived?.Invoke();
        if (ConfirmPresenceFailure is not null)
        {
            throw ConfirmPresenceFailure;
        }
    }

    public bool HasSubscribers()
    {
        if (MatchFound is not null)
        {
            return true;
        }

        if (PresenceRequested is not null)
        {
            return true;
        }

        if (SearchEnded is not null)
        {
            return true;
        }

        if (MatchTakenOver is not null)
        {
            return true;
        }

        return Disconnected is not null;
    }

    public void RaiseMatchFound(IReadOnlyList<FoundMatchParticipant> participants)
    {
        var matchFound = new MatchFoundEventArgs(FoundMatchId, _classicFormat, participants);
        MatchFound?.Invoke(this, matchFound);
    }

    public void RaisePresenceRequested(TimeSpan responseWindow)
    {
        var presenceRequest = new PresenceRequestedEventArgs(responseWindow);
        PresenceRequested?.Invoke(this, presenceRequest);
    }

    public void RaiseSearchEnded(SearchEndReason reason)
    {
        var searchEnd = new SearchEndedEventArgs(reason);
        SearchEnded?.Invoke(this, searchEnd);
    }

    public void RaiseMatchTakenOver()
    {
        MatchTakenOver?.Invoke(this, EventArgs.Empty);
    }

    public void RaiseDisconnected()
    {
        Disconnected?.Invoke(this, EventArgs.Empty);
    }
}
