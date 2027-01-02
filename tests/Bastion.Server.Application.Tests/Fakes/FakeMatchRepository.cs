using System;
using System.Collections.Generic;
using Bastion.Domain.Chat;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Tests.GameModes;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeMatchRepository : IMatchRepository
{
    public FakeMatchRepository()
    {
        AccountIdsWithUnfinishedParticipation = [];
        ActiveGameMode = GameModeSampleFactory.CreateClassic();
        EloRatingsByAccountId = [];
        SavedMatches = [];
        UnfinishedParticipantAccountIdsByMatchId = [];
        SavedMatchChatMessages = [];
        MatchesById = [];
        MatchesSavedWithDeparture = [];
        MatchesSavedWithMove = [];
        StoredModeStatistics = [];
        ClosuresSavedWithMove = [];
        ClosuresSavedWithoutMove = [];
        MatchIdsWithRunOutClock = [];
        MatchIdsWithAbsentPlayer = [];
        UnfinishedMatchIdsByAccountId = [];
        NicknamesByAccountId = [];
        MatchesSavedWithConnection = [];
        MissedMatchIdsByAccountId = [];
        MatchesInProgress = [];
        RecoveredMatches = [];
        MatchesSavedWithDrawOffer = [];
    }

    public HashSet<int> AccountIdsWithUnfinishedParticipation { get; }

    public GameMode? ActiveGameMode { get; set; }

    public Dictionary<int, short> EloRatingsByAccountId { get; }

    public List<Match> SavedMatches { get; }

    public int NextMatchId { get; set; }

    public MatchRepositoryException? MatchSaveFailure { get; set; }

    public MatchRepositoryException? MoveSaveFailure { get; set; }

    public MatchRepositoryException? ChangeSaveFailure { get; set; }

    public Action? SaveFailing { get; set; }

    public Dictionary<int, List<int>> UnfinishedParticipantAccountIdsByMatchId { get; }

    public List<Message> SavedMatchChatMessages { get; }

    public MatchRepositoryException? MatchChatMessageSaveFailure { get; set; }

    public Dictionary<int, Match> MatchesById { get; }

    public List<Match> MatchesSavedWithDeparture { get; }

    public List<Match> MatchesSavedWithMove { get; }

    public List<ModeStatistic> StoredModeStatistics { get; }

    public List<MatchClosure> ClosuresSavedWithMove { get; }

    public List<MatchClosure> ClosuresSavedWithoutMove { get; }

    public MatchRepositoryException? ClosureSaveFailure { get; set; }

    public List<int> MatchIdsWithRunOutClock { get; }

    public MatchRepositoryException? RunOutClockListFailure { get; set; }

    public List<int> MatchIdsWithAbsentPlayer { get; }

    public MatchRepositoryException? MatchReadFailure { get; set; }

    public MatchRepositoryException? UnfinishedParticipationFailure { get; set; }

    public Dictionary<int, int> UnfinishedMatchIdsByAccountId { get; }

    public Dictionary<int, int> MissedMatchIdsByAccountId { get; }

    public DateTime MissedSince { get; private set; }

    public Dictionary<int, string> NicknamesByAccountId { get; }

    public List<Match> MatchesSavedWithConnection { get; }

    public List<Match> MatchesInProgress { get; }

    public List<Match> RecoveredMatches { get; }

    public MatchRepositoryException? RecoverySaveFailure { get; set; }

    public List<Match> MatchesSavedWithDrawOffer { get; }

    public bool HasUnfinishedParticipation(int accountId)
    {
        if (UnfinishedParticipationFailure is not null)
        {
            throw UnfinishedParticipationFailure;
        }

        return AccountIdsWithUnfinishedParticipation.Contains(accountId);
    }

    public Lookup<GameMode> FindActiveGameMode(GameModeCode code)
    {
        if (ActiveGameMode?.Code != code)
        {
            return Lookup.Missing<GameMode>($"GameModeCode={code}");
        }

        return Lookup.FromNullable(ActiveGameMode, $"GameModeCode={code}");
    }

    public IReadOnlyDictionary<int, short> FindEloRatingsByAccountId(
        byte gameModeId,
        IReadOnlyCollection<int> accountIds)
    {
        return EloRatingsByAccountId;
    }

    public Lookup<short> FindEloRating(int accountId, GameModeCode code)
    {
        if (!EloRatingsByAccountId.TryGetValue(accountId, out short eloRating))
        {
            return Lookup.Missing<short>($"AccountId={accountId}; GameModeCode={code}");
        }

        return Lookup.Found(eloRating);
    }

    public int SaveMatch(Match match)
    {
        if (MatchSaveFailure is not null)
        {
            throw MatchSaveFailure;
        }

        SavedMatches.Add(match);
        return NextMatchId;
    }

    public IReadOnlyList<int> FindAccountIdsWithUnfinishedParticipation(int matchId)
    {
        IReadOnlyList<int>? accountIds = UnfinishedParticipantAccountIdsByMatchId.GetValueOrDefault(matchId);
        return accountIds ?? Array.Empty<int>();
    }

    public long SaveMatchChatMessage(Message message)
    {
        if (MatchChatMessageSaveFailure is not null)
        {
            throw MatchChatMessageSaveFailure;
        }

        SavedMatchChatMessages.Add(message);
        return SavedMatchChatMessages.Count;
    }

    public Lookup<Match> FindMatch(int matchId)
    {
        if (MatchReadFailure is not null)
        {
            throw MatchReadFailure;
        }

        Match? match = MatchesById.GetValueOrDefault(matchId);
        return Lookup.FromNullable(match, $"MatchId={matchId}");
    }

    public void SaveDeparture(Match match)
    {
        ThrowChangeSaveFailure();
        MatchesSavedWithDeparture.Add(match);
    }

    public Lookup<GameMode> FindGameMode(byte gameModeId)
    {
        if (ActiveGameMode?.GameModeId != gameModeId)
        {
            return Lookup.Missing<GameMode>($"GameModeId={gameModeId}");
        }

        return Lookup.FromNullable(ActiveGameMode, $"GameModeId={gameModeId}");
    }

    public void SaveMove(Match match)
    {
        if (MoveSaveFailure is not null)
        {
            SaveFailing?.Invoke();
            throw MoveSaveFailure;
        }

        MatchesSavedWithMove.Add(match);
    }

    public IReadOnlyList<ModeStatistic> FindModeStatistics(byte gameModeId, IReadOnlyCollection<int> accountIds)
    {
        return StoredModeStatistics;
    }

    public void SaveFinalMove(MatchClosure closure)
    {
        if (ClosureSaveFailure is not null)
        {
            SaveFailing?.Invoke();
            throw ClosureSaveFailure;
        }

        ClosuresSavedWithMove.Add(closure);
    }

    public void SaveClosureWithoutMove(MatchClosure closure)
    {
        if (ClosureSaveFailure is not null)
        {
            SaveFailing?.Invoke();
            throw ClosureSaveFailure;
        }

        ClosuresSavedWithoutMove.Add(closure);
    }

    public IReadOnlyList<int> FindMatchIdsWithRunOutClock(DateTime now)
    {
        if (RunOutClockListFailure is not null)
        {
            throw RunOutClockListFailure;
        }

        return MatchIdsWithRunOutClock;
    }

    public IReadOnlyList<int> FindMatchIdsWithAbsentPlayer(DateTime now)
    {
        return MatchIdsWithAbsentPlayer;
    }

    public Lookup<int> FindUnfinishedMatchId(int accountId)
    {
        if (!UnfinishedMatchIdsByAccountId.TryGetValue(accountId, out int matchId))
        {
            return Lookup.Missing<int>($"AccountId={accountId}");
        }

        return Lookup.Found(matchId);
    }

    public Lookup<int> FindMissedMatchId(int accountId, DateTime missedSince)
    {
        MissedSince = missedSince;
        bool isMissed = MissedMatchIdsByAccountId.TryGetValue(accountId, out int matchId);
        return isMissed ? Lookup.Found(matchId) : Lookup.Missing<int>($"AccountId={accountId}");
    }

    public IReadOnlyDictionary<int, string> FindNicknames(IReadOnlyCollection<int> accountIds)
    {
        return NicknamesByAccountId;
    }

    public void SaveConnection(Match match)
    {
        ThrowChangeSaveFailure();
        MatchesSavedWithConnection.Add(match);
    }

    public void SaveDrawOffer(Match match)
    {
        ThrowChangeSaveFailure();
        MatchesSavedWithDrawOffer.Add(match);
    }

    public IReadOnlyList<Match> FindMatchesInProgress()
    {
        return MatchesInProgress;
    }

    public void SaveRecoveredMatches(IReadOnlyList<Match> matches)
    {
        if (RecoverySaveFailure is not null)
        {
            throw RecoverySaveFailure;
        }

        RecoveredMatches.AddRange(matches);
    }

    private void ThrowChangeSaveFailure()
    {
        if (ChangeSaveFailure is null)
        {
            return;
        }

        SaveFailing?.Invoke();
        throw ChangeSaveFailure;
    }
}
