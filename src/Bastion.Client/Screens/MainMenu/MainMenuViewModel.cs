using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Notifications.Matchmaking;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.History;
using Bastion.Client.Screens.MainMenu.HowToPlay;
using Bastion.Client.Screens.MainMenu.Leaderboard;
using Bastion.Domain.Common;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu;

public sealed class MainMenuViewModel : ViewModel, IDisposable
{
    private const string RivalSeparator = ", ";
    private const string OngoingMatchKey = "OngoingMatch";
    private const int OngoingMatchCheckSeconds = 30;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MainMenuViewModel));
    private static readonly TimeSpan _ongoingMatchCheckInterval = TimeSpan.FromSeconds(OngoingMatchCheckSeconds);

    private readonly LoggedInSession _session;
    private readonly INotificationClient _notifications;
    private readonly IMatchClient _matches;
    private readonly LeaderboardViewModel _leaderboard;
    private readonly MatchHistoryViewModel _matchHistory;
    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _uiContext;
    private readonly ITimer _retryTimer;
    private int _attemptNumber;
    private FoundOngoingMatch _missedMatch = FoundOngoingMatch.None;
    private bool _isWatchingMatch;
    private bool _isClosed;

    public MainMenuViewModel(
        LoggedInSession session,
        INotificationClient notifications,
        IMatchClient matches,
        LeaderboardViewModel leaderboard,
        MatchHistoryViewModel matchHistory,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(notifications);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(leaderboard);
        ArgumentNullException.ThrowIfNull(matchHistory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _session = session;
        _notifications = notifications;
        _matches = matches;
        _leaderboard = leaderboard;
        _matchHistory = matchHistory;
        _timeProvider = timeProvider;
        _retryTimer = timeProvider.CreateTimer(HandleRetryTimer, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _uiContext = SynchronizationContext.Current;
        Nickname = session.Nickname;
        IsGuest = session.IsGuest;
        HowToPlay = new HowToPlayViewModel();
        ReturningDetailText = string.Empty;
        NoticeText = string.Empty;
        _notifications.Disconnected += HandleDisconnected;
    }

    public string Nickname { get; }

    public bool IsGuest { get; }

    public HowToPlayViewModel HowToPlay { get; }

    public string IdentityDetailKey =>
        IsGuest ? nameof(Strings.MainMenuGuestMark) : nameof(Strings.MainMenuClassicMode);

    public string LeaveSessionKey =>
        IsGuest ? nameof(Strings.CommonExitButton) : nameof(Strings.SettingsLogoutButton);

    public bool IsReturningToMatch
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string ReturningDetailText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(ReturningDetailText))]
    public bool HasReturningDetail => ReturningDetailText.Length > 0;

    public bool IsOffline
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool HasOngoingMatch
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsOngoingMatchDialogOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string NoticeText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(NoticeText))]
    public bool HasNotice => NoticeText.Length > 0;

    public event EventHandler<MatchResumedEventArgs>? MatchResumed;

    public event EventHandler? OngoingMatchFound;

    public event EventHandler? MatchMissed;

    public event EventHandler? Reconnected;

    public event EventHandler? SessionEnded;

    public event EventHandler? SessionLeft;

    public Task RestoreNotifications()
    {
        if (_notifications.IsConnected)
        {
            return Task.CompletedTask;
        }

        return ConnectNotifications();
    }

    public async Task ConnectNotifications()
    {
        try
        {
            await Task.Run(() => _notifications.Connect(_session.Token));
            await FinishConnecting();
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The notification channel could not be connected because the session is no longer valid.", ex);
            IsOffline = false;
            EndSessionUnlessClosed();
        }
        catch (ServerUnreachableException ex)
        {
            ReportConnectFailure(ex);
        }
        catch (ConnectionLostException ex)
        {
            ReportConnectFailure(ex);
        }
        catch (ServerErrorException ex)
        {
            ReportConnectFailure(ex);
        }
    }

    public async Task ReturnToOngoingMatch()
    {
        FoundOngoingMatch ongoingMatch = await LookUntilAnswered();
        if (ongoingMatch.Match is null)
        {
            await OpenMissedMatch(ongoingMatch);
            return;
        }

        await RejoinWithRivals(ongoingMatch.Match.FoundMatch);
    }

    public async Task WatchOngoingMatch()
    {
        await RefreshOngoingMatch();
        await RefreshWhileInProgress();
    }

    public Task ShowMissedMatch()
    {
        return OpenMissedMatch(_missedMatch);
    }

    public async Task ReportUnfinishedMatch()
    {
        IsOngoingMatchDialogOpen = true;
        HasOngoingMatch = true;
        await RefreshWhileInProgress();
    }

    public void CloseOngoingMatchDialog()
    {
        IsOngoingMatchDialogOpen = false;
    }

    public async Task ReturnFromMenu()
    {
        CloseOngoingMatchDialog();
        if (IsReturningToMatch)
        {
            return;
        }

        DismissNotice();
        ReturningDetailText = string.Empty;
        IsReturningToMatch = true;
        try
        {
            await OpenOngoingMatch();
        }
        finally
        {
            IsReturningToMatch = false;
        }
    }

    public void DismissNotice()
    {
        NoticeText = string.Empty;
    }

    public void LeaveSession()
    {
        if (_isClosed)
        {
            return;
        }

        _logger.Warn("The player left without the server; it keeps the session open until it expires.");
        _isClosed = true;
        SessionLeft?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _isClosed = true;
        _retryTimer.Dispose();
        _notifications.Disconnected -= HandleDisconnected;
    }

    private void HandleDisconnected(object? sender, EventArgs e)
    {
        UiThread.Run(_uiContext, StartReconnecting);
    }

    private void StartReconnecting()
    {
        if (_isClosed || IsOffline)
        {
            return;
        }

        _logger.Warn("The notification channel dropped in the menu; it is connected again on its own.");
        _attemptNumber = 0;
        IsOffline = true;
        ScheduleAttempt();
    }

    private void ScheduleAttempt()
    {
        if (_isClosed)
        {
            return;
        }

        TimeSpan delay = ReconnectionDelays.Find(_attemptNumber);
        _attemptNumber++;
        _retryTimer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private void HandleRetryTimer(object? state)
    {
        UiThread.Run(_uiContext, StartAttempt);
    }

    private void StartAttempt()
    {
        if (_isClosed)
        {
            return;
        }

        _ = ConnectNotifications();
    }

    private async Task FinishConnecting()
    {
        _attemptNumber = 0;
        bool wasOffline = IsOffline;
        IsOffline = false;
        if (!_notifications.IsConnected)
        {
            StartReconnecting();
            return;
        }

        if (!wasOffline || _isClosed)
        {
            await ReloadPanelsUnlessClosed();
            return;
        }

        Reconnected?.Invoke(this, EventArgs.Empty);
        Task watching = WatchOngoingMatch();
        await ReloadPanelsUnlessClosed();
        await watching;
    }

    private async Task ReloadPanelsUnlessClosed()
    {
        if (_isClosed)
        {
            return;
        }

        await _leaderboard.ReloadAfterReconnection();
        await _matchHistory.ReloadAfterReconnection();
    }

    private void EndSessionUnlessClosed()
    {
        if (_isClosed)
        {
            return;
        }

        _isClosed = true;
        SessionEnded?.Invoke(this, EventArgs.Empty);
    }

    private void ReportConnectFailure(Exception cause)
    {
        _logger.Warn(
            $"The notification channel could not be connected; it is tried again. Attempt={_attemptNumber}",
            cause);
        IsOffline = true;
        ScheduleAttempt();
    }

    private async Task RefreshOngoingMatch()
    {
        FoundOngoingMatch ongoingMatch = await LookUntilAnswered();
        HasOngoingMatch = ongoingMatch.Match is not null;
        if (HasOngoingMatch)
        {
            OngoingMatchFound?.Invoke(this, EventArgs.Empty);
        }
        else if (ongoingMatch.HasMissedMatch && !_isClosed)
        {
            _missedMatch = ongoingMatch;
            MatchMissed?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task RefreshWhileInProgress()
    {
        if (_isWatchingMatch)
        {
            return;
        }

        _isWatchingMatch = true;
        try
        {
            await RefreshUntilOver();
        }
        finally
        {
            _isWatchingMatch = false;
        }
    }

    private async Task RefreshUntilOver()
    {
        while (HasOngoingMatch)
        {
            await Task.Delay(_ongoingMatchCheckInterval, _timeProvider);
            await RefreshOngoingMatch();
        }
    }

    private async Task OpenOngoingMatch()
    {
        FoundOngoingMatch ongoingMatch = await LookUntilAnswered();
        RejoinOutcome outcome = ongoingMatch.Match is null
            ? await OpenMissedMatch(ongoingMatch)
            : await RejoinWithRivals(ongoingMatch.Match.FoundMatch);
        if (outcome == RejoinOutcome.MatchOver)
        {
            ReportMatchOver();
        }
    }

    private async Task<RejoinOutcome> OpenMissedMatch(FoundOngoingMatch ongoingMatch)
    {
        if (!ongoingMatch.HasMissedMatch || _isClosed)
        {
            return RejoinOutcome.MatchOver;
        }

        RejoinOutcome outcome = await TryRejoin(ongoingMatch.MissedMatchId);
        return outcome == RejoinOutcome.Unanswered ? RejoinOutcome.MatchOver : outcome;
    }

    private void ReportMatchOver()
    {
        if (_isClosed)
        {
            return;
        }

        HasOngoingMatch = false;
        NoticeText = Strings.OngoingMatchEnded;
    }

    private async Task<RejoinOutcome> RejoinWithRivals(MatchFoundEventArgs foundMatch)
    {
        string rivals = ListRivals(foundMatch);
        ReturningDetailText = string.Format(CultureInfo.CurrentCulture, Strings.ReturningToMatchDetailFormat, rivals);
        IsReturningToMatch = true;
        try
        {
            return await RejoinUntilBack(foundMatch.MatchId);
        }
        finally
        {
            IsReturningToMatch = false;
        }
    }

    private async Task<FoundOngoingMatch> LookUntilAnswered()
    {
        for (int attempt = 0; !_isClosed; attempt++)
        {
            Lookup<FoundOngoingMatch> answer = await TryLookForOngoingMatch();
            if (answer.IsFound)
            {
                return answer.GetValue();
            }

            await WaitBeforeNextAttempt(attempt);
        }

        return FoundOngoingMatch.None;
    }

    private async Task<Lookup<FoundOngoingMatch>> TryLookForOngoingMatch()
    {
        try
        {
            FoundOngoingMatch ongoingMatch = await Task.Run(FindOngoingMatch);
            return Lookup.Found(ongoingMatch);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The match in progress could not be looked up because the session was closed.", ex);
            EndSessionUnlessClosed();
            return Lookup.Found(FoundOngoingMatch.None);
        }
        catch (ServerUnreachableException ex)
        {
            ReportLookupFailure(ex);
        }
        catch (ConnectionLostException ex)
        {
            ReportLookupFailure(ex);
        }
        catch (ServerErrorException ex)
        {
            ReportLookupFailure(ex);
        }

        return Lookup.Missing<FoundOngoingMatch>(OngoingMatchKey);
    }

    private FoundOngoingMatch FindOngoingMatch()
    {
        return _matches.FindOngoingMatch(_session.Token);
    }

    private static void ReportLookupFailure(Exception cause)
    {
        _logger.Warn("The match in progress could not be looked up; it is tried again.", cause);
    }

    private string ListRivals(MatchFoundEventArgs foundMatch)
    {
        IEnumerable<string> rivalNames = foundMatch.Participants
            .Where(participant => !string.Equals(participant.Nickname, _session.Nickname, StringComparison.Ordinal))
            .Select(participant => PlayerNameText.Show(participant.Nickname));
        return string.Join(RivalSeparator, rivalNames);
    }

    private async Task<RejoinOutcome> RejoinUntilBack(int matchId)
    {
        for (int attempt = 0; !_isClosed; attempt++)
        {
            RejoinOutcome outcome = await TryRejoin(matchId);
            if (outcome != RejoinOutcome.Unanswered)
            {
                return outcome;
            }

            await WaitBeforeNextAttempt(attempt);
        }

        return RejoinOutcome.Unanswered;
    }

    private Task WaitBeforeNextAttempt(int attempt)
    {
        TimeSpan delay = ReconnectionDelays.Find(attempt);
        return Task.Delay(delay, _timeProvider);
    }

    private async Task<RejoinOutcome> TryRejoin(int matchId)
    {
        try
        {
            RejoinedMatch rejoinedMatch = await Task.Run(() => _matches.RejoinMatch(_session.Token, matchId));
            ResumeMatchUnlessClosed(rejoinedMatch);
            return RejoinOutcome.Resumed;
        }
        catch (MatchNotJoinedException ex)
        {
            _logger.Warn("The match in progress was over before the player came back.", ex);
            return RejoinOutcome.MatchOver;
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The match in progress could not be rejoined because the session was closed.", ex);
            EndSessionUnlessClosed();
            return RejoinOutcome.SessionEnded;
        }
        catch (ServerUnreachableException ex)
        {
            ReportRejoinFailure(ex);
        }
        catch (ConnectionLostException ex)
        {
            ReportRejoinFailure(ex);
        }
        catch (ServerErrorException ex)
        {
            ReportRejoinFailure(ex);
        }

        return RejoinOutcome.Unanswered;
    }

    private void ResumeMatchUnlessClosed(RejoinedMatch rejoinedMatch)
    {
        if (_isClosed)
        {
            return;
        }

        MatchResumed?.Invoke(this, new MatchResumedEventArgs(rejoinedMatch));
    }

    private static void ReportRejoinFailure(Exception cause)
    {
        _logger.Warn("The player could not go back to the match in progress; it is tried again.", cause);
    }
}
