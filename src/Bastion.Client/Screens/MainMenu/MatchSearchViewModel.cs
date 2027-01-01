using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications.Matchmaking;
using Bastion.Client.Networking.Sessions;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu;

public sealed class MatchSearchViewModel : ViewModel, IDisposable
{
    private const int ClockTickSeconds = 1;
    private const int MaximumAttempts = 3;
    private const int SlowSearchMinutes = 3;
    private const string ElapsedFormat = "{0:00}:{1:00}";
    private const string DetailSeparator = " · ";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchSearchViewModel));
    private static readonly TimeSpan _clockTick = TimeSpan.FromSeconds(ClockTickSeconds);
    private static readonly TimeSpan _slowSearchTime = TimeSpan.FromMinutes(SlowSearchMinutes);

    private readonly LoggedInSession _session;
    private readonly IMatchmakingClient _matchmakingClient;
    private readonly ISearchChoiceStore _searchChoices;
    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _uiContext;
    private readonly ITimer _clockTimer;
    private long _searchStartedAt;
    private long _presenceRequestedAt;
    private TimeSpan _presenceWindow;
    private RankedSearchChoice _choice;
    private bool _hasUnconfirmedSearch;
    private bool _isRestorationPending;

    public MatchSearchViewModel(
        LoggedInSession session,
        IMatchmakingClient matchmakingClient,
        ISearchChoiceStore searchChoices,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(matchmakingClient);
        ArgumentNullException.ThrowIfNull(searchChoices);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _session = session;
        _matchmakingClient = matchmakingClient;
        _searchChoices = searchChoices;
        _timeProvider = timeProvider;
        _clockTimer = timeProvider.CreateTimer(HandleClockTick, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _choice = searchChoices.LoadChoice(session.Nickname);
        Sheet = new SearchChoiceSheetViewModel(timeProvider);
        ChoiceText = RankedModes.Describe(_choice);
        _uiContext = SynchronizationContext.Current;
        Stage = MatchSearchStage.Idle;
        SearchDetail = string.Empty;
        QueueTitle = string.Empty;
        ElapsedText = string.Empty;
        PresenceMessage = string.Empty;
        PresenceErrorKey = string.Empty;
        StatusKey = string.Empty;
        _matchmakingClient.MatchFound += HandleMatchFound;
        _matchmakingClient.PresenceRequested += HandlePresenceRequested;
        _matchmakingClient.SearchEnded += HandleSearchEnded;
        _matchmakingClient.MatchTakenOver += HandleMatchTakenOver;
        _matchmakingClient.Disconnected += HandleDisconnected;
    }

    public static TimeSpan RetryDelay { get; } = TimeSpan.FromSeconds(2);

    public SearchChoiceSheetViewModel Sheet { get; }

    public string ChoiceText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public MatchSearchStage Stage
    {
        get => Get<MatchSearchStage>();
        private set => Set(value);
    }

    [DependsOn(nameof(Stage))]
    public bool IsSearching => Stage == MatchSearchStage.Searching;

    private bool IsBusy
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(Stage))]
    [DependsOn(nameof(IsBusy))]
    public bool CanStartSearch => Stage == MatchSearchStage.Idle && !IsBusy;

    [DependsOn(nameof(Stage))]
    [DependsOn(nameof(IsBusy))]
    public bool IsSearchUnavailable => !CanStartSearch && !IsSearching;

    [DependsOn(nameof(Stage))]
    [DependsOn(nameof(IsBusy))]
    public bool CanCancelSearch => Stage == MatchSearchStage.Searching && !IsBusy;

    public string SearchDetail
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string QueueTitle
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string ElapsedText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsPresenceDialogOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string PresenceMessage
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string PresenceErrorKey
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(PresenceErrorKey))]
    public bool HasPresenceError => PresenceErrorKey.Length > 0;

    private bool IsConfirmingPresence
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsPresenceDialogOpen))]
    [DependsOn(nameof(IsConfirmingPresence))]
    public bool CanConfirmPresence => IsPresenceDialogOpen && !IsConfirmingPresence;

    public string StatusKey
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(StatusKey))]
    public bool HasStatus => StatusKey.Length > 0;

    public event EventHandler<MatchFoundEventArgs>? MatchFound;

    public event EventHandler? UnfinishedMatchReported;

    public event EventHandler? OwnRoomReported;

    public event EventHandler? SessionEnded;

    public void OpenChoice()
    {
        if (!CanStartSearch)
        {
            return;
        }

        StatusKey = string.Empty;
        Sheet.Open(_choice);
    }

    public void RefreshChoiceText()
    {
        ChoiceText = RankedModes.Describe(_choice);
    }

    public async Task ConfirmChoice()
    {
        if (!Sheet.IsOpen || Sheet.IsTooSoonToAnswer())
        {
            return;
        }

        Sheet.Close();
        _choice = Sheet.GetChoice();
        ChoiceText = RankedModes.Describe(_choice);
        _searchChoices.SaveChoice(_session.Nickname, _choice);
        await StartSearch();
    }

    public async Task StartSearch()
    {
        if (!CanStartSearch)
        {
            return;
        }

        await RequestSearch();
        await RestorePendingSearch();
    }

    public async Task CancelSearch()
    {
        if (!CanCancelSearch)
        {
            return;
        }

        await RequestCancellation();
        await RestorePendingSearch();
    }

    public async Task ConfirmPresence()
    {
        if (!CanConfirmPresence)
        {
            return;
        }

        PresenceErrorKey = string.Empty;
        IsConfirmingPresence = true;
        try
        {
            SearchStepOutcome outcome = await RunUntilAnswered(
                _matchmakingClient.ConfirmPresence,
                nameof(ConfirmPresence));
            ApplyPresenceAnswer(outcome);
        }
        finally
        {
            IsConfirmingPresence = false;
        }
    }

    public async Task RestoreSearch()
    {
        _isRestorationPending = true;
        await RestorePendingSearch();
    }

    public void ClearInRoomStatus()
    {
        if (StatusKey == nameof(Strings.MatchSearchInRoom))
        {
            StatusKey = string.Empty;
        }
    }

    public void ClearConnectionStatus()
    {
        if (StatusKey is nameof(Strings.MatchSearchConnectionLost) or nameof(Strings.MatchSearchUnconfirmed))
        {
            StatusKey = string.Empty;
        }
    }

    public void Dispose()
    {
        _clockTimer.Dispose();
        _matchmakingClient.MatchFound -= HandleMatchFound;
        _matchmakingClient.PresenceRequested -= HandlePresenceRequested;
        _matchmakingClient.SearchEnded -= HandleSearchEnded;
        _matchmakingClient.MatchTakenOver -= HandleMatchTakenOver;
        _matchmakingClient.Disconnected -= HandleDisconnected;
    }

    private async Task RequestSearch()
    {
        StatusKey = string.Empty;
        IsBusy = true;
        try
        {
            RankedSearchChoice choice = _choice;
            Action<string> startSearch = token => _matchmakingClient.StartSearch(token, choice);
            SearchStepOutcome outcome = await RunSearchStep(startSearch, nameof(StartSearch));
            if (outcome == SearchStepOutcome.Done)
            {
                ShowSearching();
                return;
            }

            ReportStartFailure(outcome);
            if (outcome == SearchStepOutcome.ConnectionLost)
            {
                await WithdrawUnconfirmedSearch();
            }
        }
        catch (SearchRejectedException ex)
        {
            _logger.Warn($"The server rejected the match search. Rejection={ex.Rejection}", ex);
            ReportRejection(ex.Rejection);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RestorePendingSearch()
    {
        if (IsBusy || !_isRestorationPending)
        {
            return;
        }

        IsBusy = true;
        try
        {
            while (_isRestorationPending)
            {
                _isRestorationPending = false;
                await AgreeWithServer();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task AgreeWithServer()
    {
        if (IsSearching)
        {
            await RenewSearch();
            return;
        }

        if (_hasUnconfirmedSearch)
        {
            await WithdrawUnconfirmedSearch();
        }
    }

    private async Task RequestCancellation()
    {
        StatusKey = string.Empty;
        IsBusy = true;
        try
        {
            SearchStepOutcome outcome = await RunUntilAnswered(_matchmakingClient.CancelSearch, nameof(CancelSearch));
            ApplyCancelAnswer(outcome);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void HandleMatchFound(object? sender, MatchFoundEventArgs e)
    {
        Action endSearchWithMatch = () => EndSearchWithMatch(e);
        UiThread.Run(_uiContext, endSearchWithMatch);
    }

    private void EndSearchWithMatch(MatchFoundEventArgs foundMatch)
    {
        if (Stage == MatchSearchStage.MatchFound)
        {
            return;
        }

        StopClock();
        IsPresenceDialogOpen = false;
        Stage = MatchSearchStage.MatchFound;
        OnMatchFound(foundMatch);
    }

    private void StopClock()
    {
        _clockTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private void OnMatchFound(MatchFoundEventArgs e)
    {
        MatchFound?.Invoke(this, e);
    }

    private void HandlePresenceRequested(object? sender, PresenceRequestedEventArgs e)
    {
        Action showPresenceCheck = () => ShowPresenceCheck(e.ResponseWindow);
        UiThread.Run(_uiContext, showPresenceCheck);
    }

    private void ShowPresenceCheck(TimeSpan responseWindow)
    {
        if (Stage != MatchSearchStage.Searching)
        {
            return;
        }

        _presenceRequestedAt = _timeProvider.GetTimestamp();
        _presenceWindow = responseWindow;
        UpdatePresenceMessage();
        PresenceErrorKey = string.Empty;
        IsPresenceDialogOpen = true;
    }

    private void UpdatePresenceMessage()
    {
        TimeSpan remaining = _presenceWindow - _timeProvider.GetElapsedTime(_presenceRequestedAt);
        double roundedUpSeconds = Math.Ceiling(remaining.TotalSeconds);
        int wholeSecondsLeft = (int)roundedUpSeconds;
        int secondsLeft = Math.Max(0, wholeSecondsLeft);
        PresenceMessage = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchSearchPresenceMessageFormat,
            secondsLeft);
    }

    private void HandleSearchEnded(object? sender, SearchEndedEventArgs e)
    {
        Action finishSearch = () => FinishSearch(e.Reason);
        UiThread.Run(_uiContext, finishSearch);
    }

    private void FinishSearch(SearchEndReason reason)
    {
        switch (reason)
        {
            case SearchEndReason.PresenceExpired:
                EndActiveSearch(nameof(Strings.MatchSearchPresenceExpired));
                break;
            case SearchEndReason.MatchCreationFailed:
                EndActiveSearch(nameof(Strings.MatchSearchMatchCreationFailed));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported search end reason.");
        }
    }

    private void EndActiveSearch(string statusKey)
    {
        if (Stage != MatchSearchStage.Searching)
        {
            return;
        }

        StopClock();
        IsPresenceDialogOpen = false;
        Stage = MatchSearchStage.Idle;
        StatusKey = statusKey;
    }

    private void HandleMatchTakenOver(object? sender, EventArgs e)
    {
        Action endActiveSearch = () => EndActiveSearch(nameof(Strings.MatchTakenOverTitle));
        UiThread.Run(_uiContext, endActiveSearch);
    }

    private void HandleDisconnected(object? sender, EventArgs e)
    {
        UiThread.Run(_uiContext, EndInterruptedSearch);
    }

    private void EndInterruptedSearch()
    {
        if (!IsSearching)
        {
            return;
        }

        _hasUnconfirmedSearch = true;
        EndActiveSearch(nameof(Strings.MatchSearchConnectionLost));
    }

    private async Task<SearchStepOutcome> RunUntilAnswered(Action<string> searchStep, string stepName)
    {
        SearchStepOutcome outcome = await RunSearchStep(searchStep, stepName);
        for (int attempt = 1; attempt < MaximumAttempts && IsUnanswered(outcome); attempt++)
        {
            await Task.Delay(RetryDelay, _timeProvider);
            outcome = await RunSearchStep(searchStep, stepName);
        }

        return outcome;
    }

    private static bool IsUnanswered(SearchStepOutcome outcome)
    {
        return outcome is not SearchStepOutcome.Done and not SearchStepOutcome.SessionEnded;
    }

    private async Task<SearchStepOutcome> RunSearchStep(Action<string> searchStep, string stepName)
    {
        try
        {
            await Task.Run(() => searchStep(_session.Token));
            return SearchStepOutcome.Done;
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn($"The server turned down a match search request with an invalid session. Step={stepName}", ex);
            return SearchStepOutcome.SessionEnded;
        }
        catch (ServerUnreachableException ex)
        {
            LogSearchFailure(ex, stepName);
            return SearchStepOutcome.ServerUnreachable;
        }
        catch (ConnectionLostException ex)
        {
            LogSearchFailure(ex, stepName);
            return SearchStepOutcome.ConnectionLost;
        }
        catch (ServerErrorException ex)
        {
            LogSearchFailure(ex, stepName);
            return SearchStepOutcome.ServerFailed;
        }
    }

    private static void LogSearchFailure(Exception cause, string stepName)
    {
        _logger.Error($"A match search request failed. Step={stepName}", cause);
    }

    private void ReportStartFailure(SearchStepOutcome outcome)
    {
        if (outcome == SearchStepOutcome.SessionEnded)
        {
            EndSession();
            return;
        }

        StatusKey = ToStartFailureKey(outcome);
    }

    private void EndSession()
    {
        EndActiveSearch(string.Empty);
        SessionEnded?.Invoke(this, EventArgs.Empty);
    }

    private async Task WithdrawUnconfirmedSearch()
    {
        if (Stage != MatchSearchStage.Idle)
        {
            return;
        }

        SearchStepOutcome outcome = await RunUntilAnswered(
            _matchmakingClient.CancelSearch,
            nameof(WithdrawUnconfirmedSearch));
        _hasUnconfirmedSearch = IsUnanswered(outcome);
        if (outcome == SearchStepOutcome.SessionEnded)
        {
            EndSession();
        }
    }

    private async Task RenewSearch()
    {
        try
        {
            RankedSearchChoice choice = _choice;
            Action<string> startSearch = token => _matchmakingClient.StartSearch(token, choice);
            SearchStepOutcome outcome = await RunUntilAnswered(startSearch, nameof(RenewSearch));
            await ApplyRenewalAnswer(outcome);
        }
        catch (SearchRejectedException ex)
        {
            _logger.Warn($"The server did not keep the match search. Rejection={ex.Rejection}", ex);
            ReportLostPlace(ex.Rejection);
        }
    }

    private async Task ApplyRenewalAnswer(SearchStepOutcome outcome)
    {
        if (outcome == SearchStepOutcome.SessionEnded)
        {
            EndSession();
            return;
        }

        if (IsUnanswered(outcome))
        {
            _hasUnconfirmedSearch = true;
            EndActiveSearch(nameof(Strings.MatchSearchConnectionLost));
            return;
        }

        if (!IsSearching)
        {
            await WithdrawUnconfirmedSearch();
        }
    }

    private void ReportLostPlace(SearchRejection rejection)
    {
        if (!IsSearching)
        {
            return;
        }

        EndActiveSearch(string.Empty);
        ReportRejection(rejection);
    }

    private void ApplyCancelAnswer(SearchStepOutcome outcome)
    {
        if (outcome == SearchStepOutcome.SessionEnded)
        {
            EndSession();
            return;
        }

        if (outcome == SearchStepOutcome.Done)
        {
            EndActiveSearch(string.Empty);
            return;
        }

        if (IsSearching)
        {
            StatusKey = nameof(Strings.MatchSearchCancelFailed);
        }
    }

    private void ApplyPresenceAnswer(SearchStepOutcome outcome)
    {
        if (outcome == SearchStepOutcome.SessionEnded)
        {
            EndSession();
            return;
        }

        if (outcome == SearchStepOutcome.Done)
        {
            IsPresenceDialogOpen = false;
            return;
        }

        PresenceErrorKey = nameof(Strings.MatchSearchPresenceFailed);
    }

    private static string ToStartFailureKey(SearchStepOutcome outcome)
    {
        return outcome switch
        {
            SearchStepOutcome.Done => string.Empty,
            SearchStepOutcome.SessionEnded => string.Empty,
            SearchStepOutcome.ServerUnreachable => nameof(Strings.MatchSearchServerUnreachable),
            SearchStepOutcome.ConnectionLost => nameof(Strings.MatchSearchUnconfirmed),
            SearchStepOutcome.ServerFailed => nameof(Strings.MatchSearchUnavailable),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unsupported search step outcome."),
        };
    }

    private void ShowSearching()
    {
        if (Stage != MatchSearchStage.Idle)
        {
            return;
        }

        _hasUnconfirmedSearch = false;
        _searchStartedAt = _timeProvider.GetTimestamp();
        Stage = MatchSearchStage.Searching;
        UpdateClock();
        _clockTimer.Change(_clockTick, _clockTick);
    }

    private void UpdateClock()
    {
        if (Stage != MatchSearchStage.Searching)
        {
            return;
        }

        TimeSpan elapsed = _timeProvider.GetElapsedTime(_searchStartedAt);
        string elapsedText = FormatElapsed(elapsed);
        ElapsedText = elapsedText;
        SearchDetail = DescribeSearch(elapsed);
        QueueTitle = string.Format(CultureInfo.CurrentCulture, Strings.MainMenuQueueTitleFormat, elapsedText);
        if (IsPresenceDialogOpen)
        {
            UpdatePresenceMessage();
        }
    }

    private string DescribeSearch(TimeSpan elapsed)
    {
        if (elapsed >= _slowSearchTime)
        {
            return Strings.MatchSearchSlowNotice;
        }

        return string.Concat(ChoiceText, DetailSeparator, Strings.MatchSearchRankedTag);
    }

    private static string FormatElapsed(TimeSpan elapsed)
    {
        double totalMinutes = elapsed.TotalMinutes;
        int wholeMinutes = (int)totalMinutes;
        return string.Format(CultureInfo.InvariantCulture, ElapsedFormat, wholeMinutes, elapsed.Seconds);
    }

    private void HandleClockTick(object? state)
    {
        UiThread.Run(_uiContext, UpdateClock);
    }

    private void ReportRejection(SearchRejection rejection)
    {
        StatusKey = ToStatusKey(rejection);
        if (rejection == SearchRejection.UnfinishedMatch)
        {
            UnfinishedMatchReported?.Invoke(this, EventArgs.Empty);
        }

        if (rejection == SearchRejection.InRoom)
        {
            OwnRoomReported?.Invoke(this, EventArgs.Empty);
        }
    }

    private static string ToStatusKey(SearchRejection rejection)
    {
        return rejection switch
        {
            SearchRejection.NotificationsUnavailable => nameof(Strings.MatchSearchNotificationsUnavailable),
            SearchRejection.UnfinishedMatch => string.Empty,
            SearchRejection.InRoom => nameof(Strings.MatchSearchInRoom),
            SearchRejection.GuestAccount => nameof(Strings.RegisteredAccountsOnly),
            SearchRejection.InvalidChoice => nameof(Strings.MatchSearchInvalidChoice),
            _ => throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported search rejection."),
        };
    }
}
