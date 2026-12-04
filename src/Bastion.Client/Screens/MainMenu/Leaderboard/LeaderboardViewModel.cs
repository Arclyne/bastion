using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Profile;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Leaderboard;

public sealed class LeaderboardViewModel : ViewModel
{
    private const int FirstPageIndex = 0;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(LeaderboardViewModel));

    private static readonly RankingSelection _defaultSelection = new(
        RankingGameMode.Classic,
        RankingScope.Global,
        FirstPageIndex);

    private readonly LoggedInSession _session;
    private readonly ILeaderboardClient _leaderboard;
    private readonly ProfilePhotoCache _photos;
    private RankingSelection _shownSelection;
    private RankingSelection _requestedSelection;

    public LeaderboardViewModel(LoggedInSession session, ILeaderboardClient leaderboard, ProfilePhotoCache photos)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(leaderboard);
        ArgumentNullException.ThrowIfNull(photos);

        _session = session;
        _leaderboard = leaderboard;
        _photos = photos;
        _shownSelection = _defaultSelection;
        _requestedSelection = _defaultSelection;
        Rows = [];
        SearchResults = [];
        SelectedScope = _defaultSelection.Scope;
        SelectedGameMode = _defaultSelection.GameMode;
        OwnRow = LeaderboardRowViewModel.CreatePending(session.Nickname);
        PageText = string.Empty;
        SearchText = string.Empty;
        NoSearchResultsText = string.Empty;
    }

    public ObservableCollection<LeaderboardRowViewModel> Rows { get; }

    public ObservableCollection<LeaderboardRowViewModel> SearchResults { get; }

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

    private RankingScope SelectedScope
    {
        get => Get<RankingScope>();
        set => Set(value);
    }

    [DependsOn(nameof(SelectedScope))]
    public bool IsGlobalScope => SelectedScope == RankingScope.Global;

    [DependsOn(nameof(SelectedScope))]
    public bool IsFriendsScope => SelectedScope == RankingScope.Friends;

    private RankingGameMode SelectedGameMode
    {
        get => Get<RankingGameMode>();
        set => Set(value);
    }

    [DependsOn(nameof(SelectedGameMode))]
    public bool IsClassicMode => SelectedGameMode == RankingGameMode.Classic;

    [DependsOn(nameof(SelectedGameMode))]
    public bool IsFourPlayersMode => SelectedGameMode == RankingGameMode.FourPlayers;

    [DependsOn(nameof(SelectedGameMode))]
    public bool IsQuickMode => SelectedGameMode == RankingGameMode.Quick;

    public bool HasPage
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public LeaderboardRowViewModel OwnRow
    {
        get => Get<LeaderboardRowViewModel>();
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

    public bool HasNoQualifiedFriends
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

    public string SearchText
    {
        get => Get<string>();
        set
        {
            if (value is null)
            {
                return;
            }

            Set(value);
        }
    }

    public bool IsSearchShown
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsSearchShown))]
    public bool IsRankingShown => !IsSearchShown;

    public bool HasSearchFailed
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string NoSearchResultsText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(NoSearchResultsText))]
    public bool HasNoSearchResults => NoSearchResultsText.Length > 0;

    public event EventHandler? SessionExpired;

    public event EventHandler<ProfileRequestedEventArgs>? ProfileRequested;

    public void RequestProfile(LeaderboardRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);

        var profileRequest = new ProfileRequestedEventArgs(row.Nickname);
        ProfileRequested?.Invoke(this, profileRequest);
    }

    public Task Open()
    {
        IsOpen = true;
        ClearSearch();
        return LoadPage(_defaultSelection);
    }

    public void Close()
    {
        IsOpen = false;
    }

    public Task SelectScope(RankingScope scope)
    {
        RankingSelection selection = _shownSelection with { Scope = scope, PageIndex = FirstPageIndex };
        ClearSearch();
        return LoadPage(selection);
    }

    public Task SelectGameMode(RankingGameMode gameMode)
    {
        RankingSelection selection = _shownSelection with { GameMode = gameMode, PageIndex = FirstPageIndex };
        ClearSearch();
        return LoadPage(selection);
    }

    public Task GoToNextPage()
    {
        if (!CanGoToNextPage)
        {
            return Task.CompletedTask;
        }

        int nextPageIndex = _shownSelection.PageIndex + 1;
        RankingSelection nextPage = _shownSelection with { PageIndex = nextPageIndex };
        return LoadPage(nextPage);
    }

    public Task GoToPreviousPage()
    {
        if (!CanGoToPreviousPage)
        {
            return Task.CompletedTask;
        }

        int previousPageIndex = _shownSelection.PageIndex - 1;
        RankingSelection previousPage = _shownSelection with { PageIndex = previousPageIndex };
        return LoadPage(previousPage);
    }

    public Task Reload()
    {
        return LoadPage(_requestedSelection);
    }

    public Task ReloadAfterReconnection()
    {
        if (!IsOpen || !IsConnectionLost)
        {
            return Task.CompletedTask;
        }

        return LoadPage(_shownSelection);
    }

    public Task Search()
    {
        string searchText = SearchText.Trim();
        if (searchText.Length == 0)
        {
            ClearSearch();
            return Task.CompletedTask;
        }

        var searchTerm = new RankingSearchTerm(SelectedGameMode, searchText);
        Func<Task> showFoundPlayers = () => ShowFoundPlayers(searchTerm);
        return RunRequest(showFoundPlayers, ShowSearchFailure, ShowSearchFailure);
    }

    public void ClearSearch()
    {
        SearchResults.Clear();
        SearchText = string.Empty;
        NoSearchResultsText = string.Empty;
        HasSearchFailed = false;
        IsSearchShown = false;
    }

    private Task LoadPage(RankingSelection selection)
    {
        Func<Task> showPage = () => ShowPage(selection);
        return RunRequest(showPage, ShowLoadFailure, ShowConnectionLoss);
    }

    private async Task ShowPage(RankingSelection selection)
    {
        _requestedSelection = selection;
        RankingPage page = await Task.Run(() => _leaderboard.ListLeaderboardPage(_session.Token, selection));
        ShowSelection(selection, page.Paging);
        FillRows(Rows, page.Entries);
        OwnRow = new LeaderboardRowViewModel(page.OwnEntry, _session.Nickname);
        bool hasOnlyOwnRow = Rows.All(row => row.IsOwn);
        HasNoQualifiedFriends = IsFriendsScope && hasOnlyOwnRow;
        HasLoadFailed = false;
        IsConnectionLost = false;
        HasPage = true;
        await ShowPhotos([.. Rows, OwnRow]);
    }

    private void ShowSelection(RankingSelection selection, RankingPaging paging)
    {
        _shownSelection = selection with { PageIndex = paging.PageIndex };
        SelectedScope = selection.Scope;
        SelectedGameMode = selection.GameMode;
        int lastPageIndex = paging.PageCount - 1;
        int pageNumber = paging.PageIndex + 1;
        CanGoToPreviousPage = paging.PageIndex > FirstPageIndex;
        CanGoToNextPage = paging.PageIndex < lastPageIndex;
        PageText = FormatText(Strings.LeaderboardPageFormat, pageNumber, paging.PageCount);
    }

    private static string FormatText(string format, params object[] arguments)
    {
        return string.Format(CultureInfo.CurrentCulture, format, arguments);
    }

    private void FillRows(ObservableCollection<LeaderboardRowViewModel> targetRows, IReadOnlyList<RankingEntry> entries)
    {
        targetRows.Clear();
        foreach (RankingEntry entry in entries)
        {
            var row = new LeaderboardRowViewModel(entry, _session.Nickname);
            targetRows.Add(row);
        }
    }

    private async Task ShowPhotos(IReadOnlyList<LeaderboardRowViewModel> rows)
    {
        foreach (LeaderboardRowViewModel row in rows)
        {
            byte[] photo = await _photos.ReadPhoto(row.Nickname, row.Avatar);
            row.ShowPhoto(photo);
        }
    }

    private async Task RunRequest(Func<Task> request, Action failureHandler, Action connectionLossHandler)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await request();
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The leaderboard request was not completed because the session is no longer valid.", ex);
            OnSessionExpired();
        }
        catch (RankingRejectedException ex)
        {
            _logger.Warn($"The server rejected the leaderboard request. Rejection={ex.Rejection}", ex);
            failureHandler();
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The leaderboard request could not be completed.", ex);
            failureHandler();
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The leaderboard request was not completed because the connection was lost.", ex);
            connectionLossHandler();
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The leaderboard request was not completed because the server is unreachable.", ex);
            connectionLossHandler();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OnSessionExpired()
    {
        SessionExpired?.Invoke(this, EventArgs.Empty);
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
        HasNoQualifiedFriends = false;
        HasLoadFailed = true;
    }

    private async Task ShowFoundPlayers(RankingSearchTerm searchTerm)
    {
        IReadOnlyList<RankingEntry> entries = await Task.Run(
            () => _leaderboard.SearchLeaderboardPlayers(_session.Token, searchTerm));
        FillRows(SearchResults, entries);
        NoSearchResultsText = DescribeMissingPlayers(searchTerm.Text);
        HasSearchFailed = false;
        IsSearchShown = true;
        await ShowPhotos([.. SearchResults]);
    }

    private string DescribeMissingPlayers(string searchText)
    {
        if (SearchResults.Count > 0)
        {
            return string.Empty;
        }

        return FormatText(Strings.LeaderboardNoResultsFormat, searchText);
    }

    private void ShowSearchFailure()
    {
        SearchResults.Clear();
        NoSearchResultsText = string.Empty;
        HasSearchFailed = true;
        IsSearchShown = true;
    }
}
