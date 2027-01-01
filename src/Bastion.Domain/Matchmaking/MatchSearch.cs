using System;

using Bastion.Domain.Profiles;

namespace Bastion.Domain.Matchmaking;

public class MatchSearch
{
    private DateTime _lastConfirmedAt;
    private DateTime? _presenceRequestedAt;
    private SearchStatus _status = SearchStatus.Searching;
    private int _pairingCount;

    public MatchSearch(int accountId, string nickname, short eloRating, SearchChoice choice, DateTime startedAt)
    {
        ArgumentNullException.ThrowIfNull(nickname);
        ArgumentNullException.ThrowIfNull(choice);

        AccountId = accountId;
        Nickname = nickname;
        EloRating = eloRating;
        Choice = choice;
        StartedAt = startedAt;
        _lastConfirmedAt = startedAt;
    }

    public int AccountId { get; }

    public string Nickname { get; }

    public ProfileAvatar Avatar { get; init; } = ProfileAvatar.Default;

    public short EloRating { get; }

    public SearchChoice Choice { get; }

    public DateTime StartedAt { get; }

    public bool IsSearching()
    {
        return _status == SearchStatus.Searching;
    }

    public bool IsAwaitingPresence()
    {
        return _status == SearchStatus.AwaitingPresence;
    }

    public bool IsPaired()
    {
        return _status == SearchStatus.Paired;
    }

    public bool HasUsedUpPairings()
    {
        return IsSearching() && _pairingCount >= MatchmakingPolicy.MaximumPairingCount;
    }

    public bool CanFace(MatchSearch rival, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(rival);

        int eloDifference = Math.Abs(EloRating - rival.EloRating);
        int widestEloWindow = Math.Max(GetEloWindow(now), rival.GetEloWindow(now));
        return eloDifference <= widestEloWindow;
    }

    public void Pair()
    {
        if (!IsSearching())
        {
            throw new InvalidOperationException("Only a player who is searching can be paired.");
        }

        _status = SearchStatus.Paired;
        _pairingCount++;
    }

    public void ReturnToQueue()
    {
        if (IsPaired())
        {
            _status = SearchStatus.Searching;
        }
    }

    public void UndoPairing()
    {
        if (IsPaired())
        {
            _status = SearchStatus.Searching;
            _pairingCount--;
        }
    }

    public bool ShouldStartPresenceCheck(DateTime now)
    {
        TimeSpan timeSinceConfirmation = now - _lastConfirmedAt;
        return IsSearching() && timeSinceConfirmation >= MatchmakingPolicy.PresenceCheckInterval;
    }

    public bool HasPresenceExpired(DateTime now)
    {
        if (_presenceRequestedAt is null)
        {
            return false;
        }

        TimeSpan waitingTime = now - _presenceRequestedAt.Value;
        return waitingTime >= MatchmakingPolicy.PresenceResponseWindow;
    }

    public DateTime StartPresenceCheck(DateTime now)
    {
        if (!IsSearching())
        {
            throw new InvalidOperationException("Presence was already requested for this search.");
        }

        _status = SearchStatus.AwaitingPresence;
        _presenceRequestedAt = now;
        DateTime presenceDeadline = now + MatchmakingPolicy.PresenceResponseWindow;
        return presenceDeadline;
    }

    public void ConfirmPresence(DateTime now)
    {
        if (!IsAwaitingPresence())
        {
            return;
        }

        _status = SearchStatus.Searching;
        _presenceRequestedAt = null;
        _lastConfirmedAt = now;
    }

    private int GetEloWindow(DateTime now)
    {
        TimeSpan elapsedTime = now - StartedAt;
        TimeSpan waitingTime = elapsedTime > TimeSpan.Zero ? elapsedTime : TimeSpan.Zero;
        return MatchmakingPolicy.GetEloWindow(waitingTime);
    }
}
