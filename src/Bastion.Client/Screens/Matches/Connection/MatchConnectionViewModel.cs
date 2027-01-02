using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Networking.Sessions;
using Bastion.Domain.Matches;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.Matches.Connection;

public sealed class MatchConnectionViewModel : ViewModel, IDisposable
{
    private const int ToastSeconds = 3;
    private const int ReturnNoticeSeconds = 6;
    private const int EndingCountdownSeconds = 10;
    private const int RivalTickSeconds = 1;
    private const int OverdueOutcomeSeconds = 5;
    private const double FullPercent = 100;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchConnectionViewModel));
    private static readonly TimeSpan _rivalTick = TimeSpan.FromSeconds(RivalTickSeconds);
    private static readonly TimeSpan _endingCountdown = TimeSpan.FromSeconds(EndingCountdownSeconds);
    private static readonly TimeSpan _overdueOutcome = TimeSpan.FromSeconds(OverdueOutcomeSeconds);

    private readonly JoinedMatch _joinedMatch;
    private readonly MatchPlayViewModel _matchPlay;
    private readonly INotificationClient _notifications;
    private readonly IMatchClient _matches;
    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _uiContext;
    private readonly Dictionary<byte, DateTimeOffset> _awaySinceByTurnOrder = [];
    private readonly HashSet<byte> _rivalTurnOrdersWithNews = [];
    private readonly byte _ownTurnOrder;
    private readonly ITimer _retryTimer;
    private readonly ITimer _rivalTimer;
    private readonly ITimer _toastTimer;
    private DateTimeOffset _outcomeCheckedAt;
    private DateTimeOffset _ownAwaySince;
    private int _attemptNumber;
    private int _questionNumber;
    private int _unansweredQuestionCount;
    private bool _wasOwnAway;
    private bool _isClosed;

    public MatchConnectionViewModel(
        JoinedMatch joinedMatch,
        MatchPlayViewModel matchPlayViewModel,
        INotificationClient notifications,
        IMatchClient matches,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(joinedMatch);
        ArgumentNullException.ThrowIfNull(matchPlayViewModel);
        ArgumentNullException.ThrowIfNull(notifications);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _joinedMatch = joinedMatch;
        _matchPlay = matchPlayViewModel;
        _notifications = notifications;
        _matches = matches;
        _timeProvider = timeProvider;
        _retryTimer = timeProvider.CreateTimer(HandleRetryTimer, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _rivalTimer = timeProvider.CreateTimer(HandleRivalTick, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _toastTimer = timeProvider.CreateTimer(HandleToastTimer, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _uiContext = SynchronizationContext.Current;
        _ownTurnOrder = joinedMatch.GetOwnTurnOrder();
        OwnAbsenceText = string.Empty;
        RivalTitleText = string.Empty;
        CountdownText = string.Empty;
        ToastText = string.Empty;
        _notifications.Disconnected += HandleDisconnected;
        _matches.OpponentDisconnected += HandleOpponentDisconnected;
        _matches.OpponentReconnected += HandleOpponentReconnected;
        _matches.MatchTakenOver += HandleMatchTakenOver;
        _matches.ParticipationEnded += HandleParticipationEnded;
        _matchPlay.MatchEnded += HandleMatchEnded;
        _matchPlay.OwnParticipationEnded += HandleOwnParticipationEnded;
        _matchPlay.SessionEnded += HandleSessionEnded;
        _matchPlay.StateRequested += HandleStateRequested;
        _matchPlay.ConnectionDoubted += HandleConnectionDoubted;
    }

    public bool IsReconnecting
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string OwnAbsenceText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool CanLeaveForMenu
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsTakenOver
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool HasAwayRival
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string RivalTitleText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string CountdownText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsCountdownEnding
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsCountdownEnding))]
    public bool IsCountdownRunning => !IsCountdownEnding;

    public float RivalProgressPercent
    {
        get => Get<float>();
        private set => Set(value);
    }

    public string ToastText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public ConnectionToastTone ToastTone
    {
        get => Get<ConnectionToastTone>();
        private set => Set(value);
    }

    [DependsOn(nameof(ToastText))]
    public bool HasToast => ToastText.Length > 0;

    [DependsOn(nameof(ToastText))]
    [DependsOn(nameof(ToastTone))]
    public bool HasSuccessToast => ToastText.Length > 0 && ToastTone == ConnectionToastTone.Success;

    [DependsOn(nameof(ToastText))]
    [DependsOn(nameof(ToastTone))]
    public bool HasInformationToast => ToastText.Length > 0 && ToastTone == ConnectionToastTone.Information;

    public event EventHandler? AwayPlayersChanged;

    public event EventHandler? ReturnToMenuRequested;

    public event EventHandler? SessionEnded;

    public bool IsAway(byte turnOrder)
    {
        return _awaySinceByTurnOrder.ContainsKey(turnOrder);
    }

    public TimeSpan GetTimeAway(byte turnOrder)
    {
        if (!_awaySinceByTurnOrder.TryGetValue(turnOrder, out DateTimeOffset awaySince))
        {
            return TimeSpan.Zero;
        }

        return _timeProvider.GetUtcNow() - awaySince;
    }

    public bool WasAwayAtEnd(byte turnOrder)
    {
        if (turnOrder == _ownTurnOrder)
        {
            return _wasOwnAway;
        }

        return _awaySinceByTurnOrder.ContainsKey(turnOrder);
    }

    public void TrackRejoinedPlayers(RejoinedMatch rejoinedMatch)
    {
        ArgumentNullException.ThrowIfNull(rejoinedMatch);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        IEnumerable<RejoinedPlayer> rivalsWithoutNews = rejoinedMatch.Players.Where(
            player => player.TurnOrder != _ownTurnOrder && !_rivalTurnOrdersWithNews.Contains(player.TurnOrder));
        foreach (RejoinedPlayer rival in rivalsWithoutNews)
        {
            TrackRejoinedRival(rival, now);
        }

        RefreshAwayRivals();
    }

    public void EnsureConnected()
    {
        if (_notifications.IsConnected)
        {
            return;
        }

        StartReconnecting();
    }

    public Task CatchUpOnEntry()
    {
        if (_matchPlay.IsMatchOver)
        {
            return Task.CompletedTask;
        }

        if (_notifications.IsConnected)
        {
            return RefreshMatch();
        }

        StartReconnecting();
        return Task.CompletedTask;
    }

    public Task RefreshMatch()
    {
        return AskForMatch(ResumeMatch, ApplyRefreshedMatch, ReportFailedRefresh);
    }

    public Task ReconnectNow()
    {
        if (!IsReconnecting)
        {
            return Task.CompletedTask;
        }

        return AttemptReconnection();
    }

    public void GoToMenu()
    {
        IsTakenOver = false;
        StopRetrying();
        ReturnToMenuRequested?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _isClosed = true;
        _retryTimer.Dispose();
        _rivalTimer.Dispose();
        _toastTimer.Dispose();
        _notifications.Disconnected -= HandleDisconnected;
        _matches.OpponentDisconnected -= HandleOpponentDisconnected;
        _matches.OpponentReconnected -= HandleOpponentReconnected;
        _matches.MatchTakenOver -= HandleMatchTakenOver;
        _matches.ParticipationEnded -= HandleParticipationEnded;
        _matchPlay.MatchEnded -= HandleMatchEnded;
        _matchPlay.OwnParticipationEnded -= HandleOwnParticipationEnded;
        _matchPlay.SessionEnded -= HandleSessionEnded;
        _matchPlay.StateRequested -= HandleStateRequested;
        _matchPlay.ConnectionDoubted -= HandleConnectionDoubted;
    }

    private void TrackRejoinedRival(RejoinedPlayer rival, DateTimeOffset now)
    {
        if (rival.IsConnected || rival.HasEnded)
        {
            _awaySinceByTurnOrder.Remove(rival.TurnOrder);
            return;
        }

        _awaySinceByTurnOrder[rival.TurnOrder] = now - rival.TimeAway;
    }

    private void RefreshAwayRivals()
    {
        AwayPlayersChanged?.Invoke(this, EventArgs.Empty);
        if (_awaySinceByTurnOrder.Count == 0 || _matchPlay.IsMatchOver)
        {
            HasAwayRival = false;
            StopRivalTimer();
            return;
        }

        KeyValuePair<byte, DateTimeOffset> longestAway = _awaySinceByTurnOrder.MinBy(awayRival => awayRival.Value);
        ShowAwayRival(longestAway.Key, longestAway.Value);
        StartRivalTimer();
    }

    private void StopRivalTimer()
    {
        _rivalTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private void ShowAwayRival(byte turnOrder, DateTimeOffset awaySince)
    {
        string rivalName = PlayerNameText.Show(FindNickname(turnOrder));
        TimeSpan timeAway = _timeProvider.GetUtcNow() - awaySince;
        TimeSpan waitLeft = MatchConnectionPolicy.ReturnDelay - timeAway;
        TimeSpan shownWaitLeft = waitLeft > TimeSpan.Zero ? waitLeft : TimeSpan.Zero;
        double progressPercent = Math.Clamp(
            timeAway / MatchConnectionPolicy.ReturnDelay * FullPercent,
            0,
            FullPercent);
        float shownPercent = (float)progressPercent;
        RivalTitleText = string.Format(CultureInfo.CurrentCulture, Strings.RivalAwayTitleFormat, rivalName);
        CountdownText = MatchScreenText.FormatClock(shownWaitLeft);
        IsCountdownEnding = shownWaitLeft <= _endingCountdown;
        RivalProgressPercent = shownPercent;
        HasAwayRival = true;
    }

    private string FindNickname(byte turnOrder)
    {
        FoundMatchParticipant? participant = _joinedMatch.FoundMatch.Participants.FirstOrDefault(
            candidate => candidate.TurnOrder == turnOrder);
        string nickname = participant?.Nickname ?? string.Empty;
        return nickname;
    }

    private void StartRivalTimer()
    {
        _rivalTimer.Change(_rivalTick, _rivalTick);
    }

    private void HandleRivalTick(object? state)
    {
        UiThread.Run(_uiContext, FollowAwayRivals);
    }

    private void FollowAwayRivals()
    {
        RefreshAwayRivals();
        if (!IsOutcomeOverdue())
        {
            return;
        }

        _logger.Warn($"The wait for a rival is over without an outcome. MatchId={_joinedMatch.FoundMatch.MatchId}");
        _outcomeCheckedAt = _timeProvider.GetUtcNow();
        _ = AskForMatch(ResumeMatch, ApplyRefreshedMatch, ReportFailedOutcomeCheck);
    }

    private bool IsOutcomeOverdue()
    {
        if (!HasAwayRival || IsReconnecting || IsTakenOver || _unansweredQuestionCount > 0)
        {
            return false;
        }

        DateTimeOffset outcomeExpectedAt = _awaySinceByTurnOrder.Values.Min() + MatchConnectionPolicy.ReturnDelay;
        DateTimeOffset waitingSince = outcomeExpectedAt > _outcomeCheckedAt ? outcomeExpectedAt : _outcomeCheckedAt;
        return _timeProvider.GetUtcNow() - waitingSince >= _overdueOutcome;
    }

    private Task AttemptReconnection()
    {
        StopRetrying();
        if (_isClosed)
        {
            return Task.CompletedTask;
        }

        return AskForMatch(ReconnectAndRejoin, FinishReconnecting, ReportFailedAttempt);
    }

    private async Task AskForMatch(
        Func<RejoinedMatch> question,
        Action<RejoinedMatch> applyAnswer,
        Action<Exception> reportFailure)
    {
        _questionNumber++;
        _unansweredQuestionCount++;
        int questionNumber = _questionNumber;
        _rivalTurnOrdersWithNews.Clear();
        try
        {
            RejoinedMatch rejoinedMatch = await Task.Run(question);
            if (questionNumber != _questionNumber)
            {
                _logger.Info("An answer about the match was ignored because a newer question is on its way.");
                return;
            }

            applyAnswer(rejoinedMatch);
        }
        catch (MatchNotJoinedException ex)
        {
            _logger.Warn("The server says the player never played the match being rejoined.", ex);
            GoToMenu();
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The match could not be rejoined because the session was closed; it is not tried again.", ex);
            EndSession();
        }
        catch (ServerUnreachableException ex)
        {
            reportFailure(ex);
        }
        catch (ConnectionLostException ex)
        {
            reportFailure(ex);
        }
        catch (ServerErrorException ex)
        {
            reportFailure(ex);
        }
        finally
        {
            _unansweredQuestionCount--;
        }
    }

    private void EndSession()
    {
        IsReconnecting = false;
        SessionEnded?.Invoke(this, EventArgs.Empty);
    }

    private void StopRetrying()
    {
        _retryTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private RejoinedMatch ReconnectAndRejoin()
    {
        _notifications.Connect(_joinedMatch.Session.Token);
        return ResumeMatch();
    }

    private RejoinedMatch ResumeMatch()
    {
        return _matches.ResumeMatch(_joinedMatch.Session.Token, _joinedMatch.FoundMatch.MatchId);
    }

    private void FinishReconnecting(RejoinedMatch rejoinedMatch)
    {
        if (_isClosed)
        {
            return;
        }

        IsReconnecting = false;
        if (rejoinedMatch.IsPlayedElsewhere)
        {
            ShowTakenOver();
            return;
        }

        _logger.Info($"The player is back in the match. MatchId={_joinedMatch.FoundMatch.MatchId}");
        TrackRejoinedPlayers(rejoinedMatch);
        _matchPlay.ApplyRejoinedMatch(rejoinedMatch);
        if (_matchPlay.IsMatchOver)
        {
            return;
        }

        _wasOwnAway = false;
        ShowToast(Strings.MatchBack, ConnectionToastTone.Information, ReturnNoticeSeconds);
        EnsureConnected();
    }

    private void ShowToast(string text, ConnectionToastTone tone, int seconds)
    {
        ToastTone = tone;
        ToastText = text;
        var duration = TimeSpan.FromSeconds(seconds);
        _toastTimer.Change(duration, Timeout.InfiniteTimeSpan);
    }

    private void HandleToastTimer(object? state)
    {
        UiThread.Run(_uiContext, HideToast);
    }

    private void HideToast()
    {
        _toastTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        ToastText = string.Empty;
    }

    private void ReportFailedAttempt(Exception cause)
    {
        _logger.Warn($"A reconnection attempt failed; it is tried again. Attempt={_attemptNumber}", cause);
        ScheduleAttempt();
    }

    private void ScheduleAttempt()
    {
        if (_isClosed || _matchPlay.IsMatchOver)
        {
            return;
        }

        ShowOwnAbsence();
        TimeSpan delay = ReconnectionDelays.Find(_attemptNumber);
        _attemptNumber++;
        _retryTimer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private void ShowOwnAbsence()
    {
        TimeSpan timeAway = _timeProvider.GetUtcNow() - _ownAwaySince;
        CanLeaveForMenu = timeAway >= MatchConnectionPolicy.ReturnDelay;
        OwnAbsenceText = DescribeOwnAbsence();
    }

    private string DescribeOwnAbsence()
    {
        if (CanLeaveForMenu)
        {
            return Strings.LostConnectionMaybeOver;
        }

        bool isOwnClockRunning = _matchPlay.CurrentTurnOrder == _ownTurnOrder;
        return isOwnClockRunning ? Strings.LostConnectionClock : Strings.LostConnectionMatchOn;
    }

    private void HandleRetryTimer(object? state)
    {
        UiThread.Run(_uiContext, StartAttempt);
    }

    private void StartAttempt()
    {
        _ = AttemptReconnection();
    }

    private void HandleDisconnected(object? sender, EventArgs e)
    {
        UiThread.Run(_uiContext, StartReconnecting);
    }

    private void StartReconnecting()
    {
        if (_isClosed || IsReconnecting || IsTakenOver || _matchPlay.IsMatchOver)
        {
            return;
        }

        _logger.Warn($"The connection dropped during the match. MatchId={_joinedMatch.FoundMatch.MatchId}");
        _wasOwnAway = true;
        _ownAwaySince = _timeProvider.GetUtcNow();
        _attemptNumber = 0;
        IsReconnecting = true;
        _matchPlay.GoOffline();
        ScheduleAttempt();
    }

    private void HandleOpponentDisconnected(object? sender, OpponentConnectionEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        Action markRivalAway = () => MarkRivalAway(e.TurnOrder);
        UiThread.Run(_uiContext, markRivalAway);
    }

    private void MarkRivalAway(byte turnOrder)
    {
        _rivalTurnOrdersWithNews.Add(turnOrder);
        if (turnOrder == _ownTurnOrder || _awaySinceByTurnOrder.ContainsKey(turnOrder))
        {
            return;
        }

        _awaySinceByTurnOrder[turnOrder] = _timeProvider.GetUtcNow();
        RefreshAwayRivals();
    }

    private void HandleOpponentReconnected(object? sender, OpponentConnectionEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        Action markRivalBack = () => MarkRivalBack(e.TurnOrder);
        UiThread.Run(_uiContext, markRivalBack);
    }

    private void MarkRivalBack(byte turnOrder)
    {
        _rivalTurnOrdersWithNews.Add(turnOrder);
        if (!_awaySinceByTurnOrder.Remove(turnOrder))
        {
            return;
        }

        string rivalName = PlayerNameText.Show(FindNickname(turnOrder));
        string backText = string.Format(CultureInfo.CurrentCulture, Strings.RivalBackFormat, rivalName);
        ShowToast(backText, ConnectionToastTone.Success, ToastSeconds);
        RefreshAwayRivals();
    }

    private void HandleParticipationEnded(object? sender, ParticipationEndedEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        Action forgetDepartedRival = () => ForgetDepartedRival(e.DepartingTurnOrder);
        UiThread.Run(_uiContext, forgetDepartedRival);
    }

    private void ForgetDepartedRival(byte departingTurnOrder)
    {
        _rivalTurnOrdersWithNews.Add(departingTurnOrder);
        if (!_awaySinceByTurnOrder.Remove(departingTurnOrder))
        {
            return;
        }

        RefreshAwayRivals();
    }

    private void HandleMatchTakenOver(object? sender, EventArgs e)
    {
        UiThread.Run(_uiContext, ShowTakenOver);
    }

    private void ShowTakenOver()
    {
        if (_isClosed || IsReconnecting || _matchPlay.IsMatchOver)
        {
            return;
        }

        StopRetrying();
        _matchPlay.GoOffline();
        IsTakenOver = true;
    }

    private void HandleMatchEnded(object? sender, MatchEndedEventArgs e)
    {
        StopRetrying();
        IsReconnecting = false;
        RefreshAwayRivals();
    }

    private void HandleOwnParticipationEnded(object? sender, ParticipationEndedEventArgs e)
    {
        RefreshAwayRivals();
    }

    private void HandleSessionEnded(object? sender, EventArgs e)
    {
        EndSession();
    }

    private void HandleStateRequested(object? sender, EventArgs e)
    {
        _ = RefreshMatch();
    }

    private void HandleConnectionDoubted(object? sender, EventArgs e)
    {
        StartReconnecting();
    }

    private void ApplyRefreshedMatch(RejoinedMatch rejoinedMatch)
    {
        if (_isClosed || IsReconnecting || IsTakenOver || _matchPlay.IsMatchOver)
        {
            return;
        }

        if (rejoinedMatch.IsPlayedElsewhere)
        {
            ShowTakenOver();
            return;
        }

        TrackRejoinedPlayers(rejoinedMatch);
        _matchPlay.ApplyRejoinedMatch(rejoinedMatch);
    }

    private void ReportFailedOutcomeCheck(Exception cause)
    {
        if (cause is ServerErrorException)
        {
            _logger.Warn($"The outcome could not be checked. MatchId={_joinedMatch.FoundMatch.MatchId}", cause);
            return;
        }

        ReportFailedRefresh(cause);
    }

    private void ReportFailedRefresh(Exception cause)
    {
        _logger.Warn($"The match could not be refreshed. MatchId={_joinedMatch.FoundMatch.MatchId}", cause);
        StartReconnecting();
    }
}
