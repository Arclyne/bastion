using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Sessions;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu;

public sealed class MatchSearchViewModel : ViewModel, IDisposable
{
    private const int ClockTickSeconds = 1;
    private const string ElapsedFormat = "{0:00}:{1:00}";
    private const string DetailSeparator = " · ";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchSearchViewModel));
    private static readonly TimeSpan _clockTick = TimeSpan.FromSeconds(ClockTickSeconds);

    private readonly LoggedInSession _session;
    private readonly IMatchmakingClient _matchmakingClient;
    private readonly ISearchChoiceStore _searchChoices;
    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _uiContext;
    private readonly ITimer _clockTimer;
    private DateTimeOffset _searchStartedAt;
    private DateTimeOffset _presenceDeadline;
    private RankedSearchChoice _choice;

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
        Sheet = new SearchChoiceSheetViewModel();
        ChoiceText = RankedModes.Describe(_choice);
        _uiContext = SynchronizationContext.Current;
        Stage = MatchSearchStage.Idle;
        SearchDetail = string.Empty;
        PresenceMessage = string.Empty;
        StatusKey = string.Empty;
        _matchmakingClient.MatchFound += HandleMatchFound;
        _matchmakingClient.PresenceRequested += HandlePresenceRequested;
        _matchmakingClient.SearchEnded += HandleSearchEnded;
        _matchmakingClient.Disconnected += HandleDisconnected;
    }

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
    public bool CanCancelSearch => Stage == MatchSearchStage.Searching && !IsBusy;

    public string SearchDetail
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

    public string StatusKey
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(StatusKey))]
    public bool HasStatus => StatusKey.Length > 0;

    public event EventHandler<MatchFoundEventArgs>? MatchFound;

    public void OpenChoice()
    {
        if (!CanStartSearch)
        {
            return;
        }

        StatusKey = string.Empty;
        Sheet.Open(_choice);
    }

    public async Task ConfirmChoice()
    {
        if (!Sheet.IsOpen)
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

        StatusKey = string.Empty;
        IsBusy = true;
        try
        {
            RankedSearchChoice choice = _choice;
            Action<string> startSearch = token => _matchmakingClient.StartSearch(token, choice);
            string failureKey = await SendRequest(startSearch, nameof(StartSearch));
            if (failureKey.Length > 0)
            {
                StatusKey = failureKey;
                return;
            }

            ShowSearching();
        }
        catch (SearchRejectedException ex)
        {
            _logger.Warn($"The server rejected the match search. Rejection={ex.Rejection}", ex);
            StatusKey = ToStatusKey(ex.Rejection);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task CancelSearch()
    {
        if (!CanCancelSearch)
        {
            return;
        }

        IsBusy = true;
        try
        {
            string failureKey = await SendRequest(_matchmakingClient.CancelSearch, nameof(CancelSearch));
            EndActiveSearch(failureKey);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ConfirmPresence()
    {
        if (!IsPresenceDialogOpen)
        {
            return;
        }

        IsPresenceDialogOpen = false;
        string failureKey = await SendRequest(_matchmakingClient.ConfirmPresence, nameof(ConfirmPresence));
        if (failureKey.Length > 0)
        {
            EndActiveSearch(failureKey);
        }
    }

    public void Dispose()
    {
        _clockTimer.Dispose();
        _matchmakingClient.MatchFound -= HandleMatchFound;
        _matchmakingClient.PresenceRequested -= HandlePresenceRequested;
        _matchmakingClient.SearchEnded -= HandleSearchEnded;
        _matchmakingClient.Disconnected -= HandleDisconnected;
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

        _presenceDeadline = _timeProvider.GetUtcNow() + responseWindow;
        UpdatePresenceMessage();
        IsPresenceDialogOpen = true;
    }

    private void UpdatePresenceMessage()
    {
        TimeSpan remaining = _presenceDeadline - _timeProvider.GetUtcNow();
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
            case SearchEndReason.Cancelled:
                EndActiveSearch(string.Empty);
                break;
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

    private void HandleDisconnected(object? sender, EventArgs e)
    {
        Action endActiveSearch = () => EndActiveSearch(nameof(Strings.MatchSearchConnectionLost));
        UiThread.Run(_uiContext, endActiveSearch);
    }

    private async Task<string> SendRequest(Action<string> request, string operationName)
    {
        try
        {
            await Task.Run(() => request(_session.Token));
            return string.Empty;
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn($"The server turned down a match search request with an invalid session. Operation={operationName}", ex);
            return nameof(Strings.MatchSearchSessionExpired);
        }
        catch (ServerUnreachableException ex)
        {
            LogRequestFailure(ex, operationName);
            return nameof(Strings.MatchSearchUnavailable);
        }
        catch (ConnectionLostException ex)
        {
            LogRequestFailure(ex, operationName);
            return nameof(Strings.MatchSearchConnectionLost);
        }
        catch (ServerErrorException ex)
        {
            LogRequestFailure(ex, operationName);
            return nameof(Strings.MatchSearchUnavailable);
        }
    }

    private static void LogRequestFailure(Exception cause, string operationName)
    {
        _logger.Error($"A match search request failed. Operation={operationName}", cause);
    }

    private void ShowSearching()
    {
        if (Stage != MatchSearchStage.Idle)
        {
            return;
        }

        _searchStartedAt = _timeProvider.GetUtcNow();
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

        TimeSpan elapsed = _timeProvider.GetUtcNow() - _searchStartedAt;
        string elapsedText = FormatElapsed(elapsed);
        SearchDetail = string.Concat(ChoiceText, DetailSeparator, elapsedText);
        if (IsPresenceDialogOpen)
        {
            UpdatePresenceMessage();
        }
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

    private static string ToStatusKey(SearchRejection rejection)
    {
        switch (rejection)
        {
            case SearchRejection.NotificationsUnavailable:
                return nameof(Strings.MatchSearchNotificationsUnavailable);
            case SearchRejection.UnfinishedMatch:
                return nameof(Strings.MatchSearchUnfinishedMatch);
            case SearchRejection.InRoom:
                return nameof(Strings.MatchSearchInRoom);
            case SearchRejection.GuestAccount:
                return nameof(Strings.RegisteredAccountsOnly);
            case SearchRejection.InvalidChoice:
                return nameof(Strings.MatchSearchInvalidChoice);
            default:
                throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported search rejection.");
        }
    }
}
