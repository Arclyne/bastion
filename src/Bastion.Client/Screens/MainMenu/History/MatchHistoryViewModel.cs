using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Networking.Sessions;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.History;

public sealed class MatchHistoryViewModel : ViewModel
{
    private const int FirstPageIndex = 0;
    private const int OnePage = 1;
    private const int NoRows = 0;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchHistoryViewModel));

    private static readonly MatchHistoryQuery _defaultQuery = new(
        HistoryModeFilter.Any,
        HistoryEndFilter.Any,
        FirstPageIndex);

    private readonly LoggedInSession _session;
    private readonly IMatchHistoryClient _history;
    private MatchHistoryQuery _shownQuery;
    private MatchHistoryQuery _requestedQuery;

    public MatchHistoryViewModel(LoggedInSession session, IMatchHistoryClient history, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _session = session;
        _history = history;
        _shownQuery = _defaultQuery;
        _requestedQuery = _defaultQuery;
        Rows = [];
        PageText = string.Empty;
        RivalPicker = new RivalPickerViewModel(timeProvider);
    }

    public event EventHandler? SessionExpired;

    public RivalPickerViewModel RivalPicker { get; }

    public ObservableCollection<MatchHistoryRowViewModel> Rows { get; }

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    private bool IsBusy
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsBusy))]
    public bool IsIdle => !IsBusy;

    private HistoryModeFilter SelectedGameMode
    {
        get => Get<HistoryModeFilter>();
        set => Set(value);
    }

    [DependsOn(nameof(SelectedGameMode))]
    public bool IsAnyGameMode => SelectedGameMode == HistoryModeFilter.Any;

    [DependsOn(nameof(SelectedGameMode))]
    public bool IsClassicMode => SelectedGameMode == HistoryModeFilter.Classic;

    [DependsOn(nameof(SelectedGameMode))]
    public bool IsFourPlayersMode => SelectedGameMode == HistoryModeFilter.FourPlayers;

    [DependsOn(nameof(SelectedGameMode))]
    public bool IsQuickMode => SelectedGameMode == HistoryModeFilter.Quick;

    private HistoryEndFilter SelectedEndReason
    {
        get => Get<HistoryEndFilter>();
        set => Set(value);
    }

    [DependsOn(nameof(SelectedEndReason))]
    public bool IsAnyEndReason => SelectedEndReason == HistoryEndFilter.Any;

    [DependsOn(nameof(SelectedEndReason))]
    public bool IsGoalEnd => SelectedEndReason == HistoryEndFilter.Goal;

    [DependsOn(nameof(SelectedEndReason))]
    public bool IsTimeoutEnd => SelectedEndReason == HistoryEndFilter.Timeout;

    [DependsOn(nameof(SelectedEndReason))]
    public bool IsDrawEnd => SelectedEndReason == HistoryEndFilter.Draw;

    [DependsOn(nameof(SelectedEndReason))]
    public bool IsAbandonmentEnd => SelectedEndReason == HistoryEndFilter.Abandonment;

    public HistoryEmptyState EmptyState
    {
        get => Get<HistoryEmptyState>();
        private set => Set(value);
    }

    [DependsOn(nameof(EmptyState))]
    public bool HasNoMatches => EmptyState == HistoryEmptyState.NoMatches;

    [DependsOn(nameof(EmptyState))]
    public bool HasNoFilteredMatches => EmptyState == HistoryEmptyState.NoFilteredMatches;

    public bool HasPage
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string PageText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool CanGoToPreviousPage
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool CanGoToNextPage
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool HasLoadFailed
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsConnectionLost
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsGuestAccount
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public Task Open()
    {
        IsOpen = true;
        return LoadPage(_defaultQuery);
    }

    public void Close()
    {
        RivalPicker.Close();
        IsOpen = false;
    }

    public Task SelectGameMode(HistoryModeFilter gameMode)
    {
        MatchHistoryQuery query = _shownQuery with { GameMode = gameMode, PageIndex = FirstPageIndex };
        return LoadPage(query);
    }

    public Task SelectEndReason(HistoryEndFilter endReason)
    {
        MatchHistoryQuery query = _shownQuery with { EndReason = endReason, PageIndex = FirstPageIndex };
        return LoadPage(query);
    }

    public Task ClearFilters()
    {
        return LoadPage(_defaultQuery);
    }

    public Task GoToNextPage()
    {
        if (!CanGoToNextPage)
        {
            return Task.CompletedTask;
        }

        int nextPageIndex = _shownQuery.PageIndex + OnePage;
        MatchHistoryQuery nextPage = _shownQuery with { PageIndex = nextPageIndex };
        return LoadPage(nextPage);
    }

    public Task GoToPreviousPage()
    {
        if (!CanGoToPreviousPage)
        {
            return Task.CompletedTask;
        }

        int previousPageIndex = _shownQuery.PageIndex - OnePage;
        MatchHistoryQuery previousPage = _shownQuery with { PageIndex = previousPageIndex };
        return LoadPage(previousPage);
    }

    public Task Reload()
    {
        return LoadPage(_requestedQuery);
    }

    public Task ReloadAfterReconnection()
    {
        if (!IsOpen || !IsConnectionLost)
        {
            return Task.CompletedTask;
        }

        return LoadPage(_shownQuery);
    }

    private async Task LoadPage(MatchHistoryQuery query)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        _requestedQuery = query;
        try
        {
            string sessionToken = _session.Token;
            HistoryPage page = await Task.Run(() => _history.ListMatchHistory(sessionToken, query));
            ShowPage(query, page);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The match history was not loaded because the session is no longer valid.", ex);
            IsOpen = false;
            SessionExpired?.Invoke(this, EventArgs.Empty);
        }
        catch (MatchHistoryRejectedException ex)
        {
            _logger.Warn($"The server rejected the match history request. Rejection={ex.Rejection}", ex);
            ShowRejection(ex.Rejection);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not load the match history.", ex);
            ShowLoadFailure();
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection was lost while the match history was loading.", ex);
            ShowConnectionLoss();
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached to load the match history.", ex);
            ShowConnectionLoss();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowPage(MatchHistoryQuery query, HistoryPage page)
    {
        _shownQuery = query with { PageIndex = page.PageIndex };
        SelectedGameMode = query.GameMode;
        SelectedEndReason = query.EndReason;
        Rows.Clear();
        foreach (HistoryMatch match in page.Matches)
        {
            var row = new MatchHistoryRowViewModel(match);
            Rows.Add(row);
        }

        int lastPageIndex = page.PageCount - OnePage;
        int pageNumber = page.PageIndex + OnePage;
        CanGoToPreviousPage = page.PageIndex > FirstPageIndex;
        CanGoToNextPage = page.PageIndex < lastPageIndex;
        PageText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchHistoryPageFormat,
            pageNumber,
            page.PageCount);
        EmptyState = DescribeEmptyState(query);
        HasLoadFailed = false;
        IsConnectionLost = false;
        IsGuestAccount = false;
        HasPage = EmptyState == HistoryEmptyState.None;
    }

    private HistoryEmptyState DescribeEmptyState(MatchHistoryQuery query)
    {
        if (Rows.Count > NoRows)
        {
            return HistoryEmptyState.None;
        }

        bool isFiltered = query.GameMode != HistoryModeFilter.Any || query.EndReason != HistoryEndFilter.Any;
        return isFiltered ? HistoryEmptyState.NoFilteredMatches : HistoryEmptyState.NoMatches;
    }

    private void ShowRejection(MatchHistoryRejection rejection)
    {
        switch (rejection)
        {
            case MatchHistoryRejection.InvalidSelection:
                ShowLoadFailure();
                break;
            case MatchHistoryRejection.GuestAccount:
                ShowGuestAccount();
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(rejection),
                    rejection,
                    "Unsupported match history rejection.");
        }
    }

    private void ShowGuestAccount()
    {
        IsConnectionLost = false;
        HasLoadFailed = false;
        EmptyState = HistoryEmptyState.None;
        IsGuestAccount = true;
    }

    private void ShowConnectionLoss()
    {
        if (!HasPage)
        {
            ShowLoadFailure();
            return;
        }

        HasLoadFailed = false;
        IsConnectionLost = true;
    }

    private void ShowLoadFailure()
    {
        IsConnectionLost = false;
        IsGuestAccount = false;
        EmptyState = HistoryEmptyState.None;
        HasLoadFailed = true;
    }
}
