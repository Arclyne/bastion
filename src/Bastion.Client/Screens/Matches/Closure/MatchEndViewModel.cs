using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Screens.Matches.Connection;
using Bastion.Domain.Matches;
using Gum.Mvvm;

namespace Bastion.Client.Screens.Matches.Closure;

public sealed class MatchEndViewModel : ViewModel, IDisposable
{
    private const char ReasonSeparator = ' ';
    private const byte NoLeaverTurnOrder = 0;
    private const int TwoPlayerCount = 2;

    private readonly JoinedMatch _joinedMatch;
    private readonly MatchPlayViewModel _matchPlay;
    private readonly AnswerPause _answerPause;
    private readonly byte _ownTurnOrder;
    private List<MatchEndRow> _rows = [];
    private MatchConnectionViewModel? _connection;

    public MatchEndViewModel(JoinedMatch joinedMatch, MatchPlayViewModel matchPlayViewModel, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(joinedMatch);
        ArgumentNullException.ThrowIfNull(matchPlayViewModel);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _joinedMatch = joinedMatch;
        _matchPlay = matchPlayViewModel;
        _answerPause = new AnswerPause(timeProvider);
        _ownTurnOrder = joinedMatch.GetOwnTurnOrder();
        CanSearchAgain = !joinedMatch.Session.IsGuest;
        KindText = string.Empty;
        TitleText = string.Empty;
        ReasonText = string.Empty;
        EloText = string.Empty;
        EloChangeText = string.Empty;
        NoticeText = string.Empty;
        SummaryText = string.Empty;
        _matchPlay.MatchEnded += HandleMatchEnded;
        _matchPlay.OwnParticipationEnded += HandleOwnParticipationEnded;
        ShowEarlierEnd();
    }

    public bool IsShown
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string KindText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string TitleText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string ReasonText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool HasElo
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string EloText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string EloChangeText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsEloGain
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(HasElo))]
    [DependsOn(nameof(IsEloGain))]
    public bool HasEloGain => HasElo && IsEloGain;

    [DependsOn(nameof(HasElo))]
    [DependsOn(nameof(IsEloGain))]
    public bool HasEloLoss => HasElo && !IsEloGain;

    public string NoticeText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool HasNotice
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string SummaryText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool CanSearchAgain { get; }

    public IReadOnlyList<MatchEndRow> Rows => _rows;

    public event EventHandler? RowsChanged;

    public event EventHandler? ReturnToMenuRequested;

    public event EventHandler? SearchAgainRequested;

    public void FollowConnection(MatchConnectionViewModel connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        _connection = connection;
    }

    public void RequestReturnToMenu()
    {
        if (!CanAnswer())
        {
            return;
        }

        ReturnToMenuRequested?.Invoke(this, EventArgs.Empty);
    }

    public void RequestSearchAgain()
    {
        if (!CanAnswer())
        {
            return;
        }

        SearchAgainRequested?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _matchPlay.MatchEnded -= HandleMatchEnded;
        _matchPlay.OwnParticipationEnded -= HandleOwnParticipationEnded;
    }

    private bool CanAnswer()
    {
        return IsShown && _answerPause.IsOver();
    }

    private void ShowEarlierEnd()
    {
        if (_matchPlay.FinalResult is not null)
        {
            ShowFinalResult(_matchPlay.FinalResult);
            return;
        }

        if (_matchPlay.OwnDeparture is not null)
        {
            ShowOwnDeparture(_matchPlay.OwnDeparture);
        }
    }

    private void HandleMatchEnded(object? sender, MatchEndedEventArgs e)
    {
        ShowFinalResult(e);
    }

    private void ShowFinalResult(MatchEndedEventArgs matchEnd)
    {
        PlayerStanding ownStanding = FindOwnStanding(matchEnd.Standings);
        KindText = matchEnd.IsRanked ? Strings.MatchEndRankedKind : Strings.MatchEndPrivateKind;
        TitleText = MatchEndText.DescribeTitle(ownStanding, matchEnd.Standings.Count);
        ReasonText = DescribeEndReason(matchEnd, ownStanding);
        ShowElo(ownStanding, matchEnd.IsRanked);
        ShowNotice(matchEnd.IsRanked, matchEnd.EndReason, Strings.MatchEndDisconnectionNotice);
        SummaryText = MatchEndText.FormatSummary(
            matchEnd.MoveCount,
            matchEnd.PlayedSeconds,
            ownStanding.RemainingWalls);
        byte leaverTurnOrder = matchEnd.EndReason == EndedMatchReason.Abandonment
            ? matchEnd.DecidingTurnOrder
            : NoLeaverTurnOrder;
        ShowRows(matchEnd.Standings, leaverTurnOrder);
        Show();
    }

    private void Show()
    {
        _answerPause.Start();
        IsShown = true;
    }

    private PlayerStanding FindOwnStanding(IReadOnlyList<PlayerStanding> standings)
    {
        return standings.First(standing => standing.TurnOrder == _ownTurnOrder);
    }

    private string DescribeEndReason(MatchEndedEventArgs e, PlayerStanding ownStanding)
    {
        string reason = DescribeReason(e.EndReason, e.DecidingTurnOrder);
        bool isTwoPlayerDisconnection = e.EndReason == EndedMatchReason.Disconnection
            && e.Standings.Count == TwoPlayerCount;
        if (!isTwoPlayerDisconnection)
        {
            return reason;
        }

        string verdict = MatchEndText.DescribeDisconnectionVerdict(ownStanding.Result, e.MoveCount);
        return string.Join(ReasonSeparator, reason, verdict);
    }

    private string DescribeReason(EndedMatchReason endReason, byte decidingTurnOrder)
    {
        if (endReason == EndedMatchReason.Abandonment && WasAwayAtEnd(decidingTurnOrder))
        {
            return DescribeLostConnection(decidingTurnOrder);
        }

        if (decidingTurnOrder == _ownTurnOrder)
        {
            return MatchEndText.DescribeOwnReason(endReason);
        }

        string decidingNickname = FindNickname(decidingTurnOrder);
        return MatchEndText.DescribeRivalReason(endReason, decidingNickname);
    }

    private bool WasAwayAtEnd(byte turnOrder)
    {
        return _connection is not null && _connection.WasAwayAtEnd(turnOrder);
    }

    private string DescribeLostConnection(byte decidingTurnOrder)
    {
        if (decidingTurnOrder == _ownTurnOrder)
        {
            return Strings.MatchEndOwnLostConnection;
        }

        string decidingNickname = FindNickname(decidingTurnOrder);
        string decidingName = PlayerNameText.Show(decidingNickname);
        return string.Format(CultureInfo.CurrentCulture, Strings.MatchEndRivalLostConnectionFormat, decidingName);
    }

    private string FindNickname(byte turnOrder)
    {
        FoundMatchParticipant? participant = _joinedMatch.FoundMatch.Participants.FirstOrDefault(
            candidate => candidate.TurnOrder == turnOrder);
        string nickname = participant?.Nickname ?? string.Empty;
        return nickname;
    }

    private void ShowElo(PlayerStanding ownStanding, bool isRanked)
    {
        HasElo = false;
        if (!isRanked)
        {
            return;
        }

        if (ownStanding.InitialElo is null)
        {
            return;
        }

        if (ownStanding.FinalElo is null)
        {
            return;
        }

        int eloChange = ownStanding.FinalElo.Value - ownStanding.InitialElo.Value;
        EloText = MatchEndText.FormatEloTransition(ownStanding.InitialElo.Value, ownStanding.FinalElo.Value);
        EloChangeText = MatchEndText.FormatEloChange(eloChange);
        IsEloGain = eloChange >= 0;
        HasElo = true;
    }

    private void ShowNotice(bool isRanked, EndedMatchReason endReason, string disconnectionNotice)
    {
        if (!isRanked)
        {
            NoticeText = Strings.MatchEndPrivateNotice;
            HasNotice = true;
            return;
        }

        NoticeText = disconnectionNotice;
        HasNotice = endReason == EndedMatchReason.Disconnection && !HasElo;
    }

    private void ShowRows(IReadOnlyList<PlayerStanding> standings, byte leaverTurnOrder)
    {
        IEnumerable<MatchEndRow> rows = standings.Select(standing => ToRow(standing, standings.Count, leaverTurnOrder));
        _rows = [.. rows];
        RowsChanged?.Invoke(this, EventArgs.Empty);
    }

    private MatchEndRow ToRow(PlayerStanding standing, int playerCount, byte leaverTurnOrder)
    {
        bool hasAbandoned = standing.TurnOrder == leaverTurnOrder;
        string nickname = FindNickname(standing.TurnOrder);
        PawnSymbol pawnSymbol = Participation.GetPawnSymbol(standing.TurnOrder);
        string placeText = MatchEndText.FormatPlace(standing, playerCount);
        string resultText = MatchEndText.DescribeResult(standing, hasAbandoned);
        return new MatchEndRow
        {
            Nickname = nickname,
            IsOwn = standing.TurnOrder == _ownTurnOrder,
            PawnSymbol = pawnSymbol,
            PlaceText = placeText,
            ResultText = resultText,
        };
    }

    private void HandleOwnParticipationEnded(object? sender, ParticipationEndedEventArgs e)
    {
        ShowOwnDeparture(e);
    }

    private void ShowOwnDeparture(ParticipationEndedEventArgs ownDeparture)
    {
        PlayerStanding ownStanding = FindOwnStanding(ownDeparture.Standings);
        string ownReason = MatchEndText.DescribeOwnReason(ownDeparture.EndReason);
        string goesOn = MatchEndText.DescribeMatchGoesOn(ownDeparture.ActivePlayerCount);
        KindText = ownDeparture.IsRanked ? Strings.MatchEndOwnPartRankedKind : Strings.MatchEndOwnPartKind;
        TitleText = MatchEndText.DescribeTitle(ownStanding, ownDeparture.Standings.Count);
        ReasonText = string.Join(ReasonSeparator, ownReason, goesOn);
        ShowElo(ownStanding, ownDeparture.IsRanked);
        ShowNotice(ownDeparture.IsRanked, ownDeparture.EndReason, Strings.MatchEndOwnDisconnectionNotice);
        SummaryText = MatchEndText.FormatSummary(
            ownDeparture.MoveCount,
            ownDeparture.PlayedSeconds,
            ownStanding.RemainingWalls);
        ShowRows(ownDeparture.Standings, NoLeaverTurnOrder);
        Show();
    }
}
