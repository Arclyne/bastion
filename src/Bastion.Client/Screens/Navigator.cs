using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Notifications.Matchmaking;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Screens.Login;
using Bastion.Client.Screens.MainMenu;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Screens.MainMenu.Friends.Roster;
using Bastion.Client.Screens.MainMenu.History;
using Bastion.Client.Screens.MainMenu.Leaderboard;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Screens.Matches.Abandonment;
using Bastion.Client.Screens.Matches.Connection;
using Bastion.Client.Screens.Matches.Draws;
using Bastion.Client.Screens.Matches.Versus;
using Bastion.Client.Screens.Registration;
using Bastion.Client.Screens.Reports;
using log4net;

namespace Bastion.Client.Screens;

public sealed class Navigator : INavigator, IDisposable
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(Navigator));

    private readonly ServerConnection _connection;
    private readonly ILanguageService _languages;
    private readonly IClipboard _clipboard;
    private readonly IWebBrowser _webBrowser;
    private readonly TimeProvider _timeProvider;
    private readonly IPhotoDropSource _photoDrops;
    private readonly IPhotoPreparer _photoPreparer;
    private readonly ISearchChoiceStore _searchChoices;
    private readonly IScreenHost _screenHost;
    private readonly List<IDisposable> _screenViewModels = [];
    private readonly SynchronizationContext? _uiContext;
    private ScreenView? _currentScreen;
    private LoggedInSession? _loggedInSession;
    private JoinedMatch? _joinedMatch;
    private JoinedMatchViewModelSet? _joinedMatchViewModels;
    private Action? _skipVersusCountdown;
    private bool _isGameExitConfirmed;

    public Navigator(
        ServerConnection connection,
        ILanguageService languages,
        IClipboard clipboard,
        IWebBrowser webBrowser,
        TimeProvider timeProvider,
        IPhotoDropSource photoDrops,
        IPhotoPreparer photoPreparer,
        ISearchChoiceStore searchChoices,
        IScreenHost screenHost)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(webBrowser);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(photoDrops);
        ArgumentNullException.ThrowIfNull(photoPreparer);
        ArgumentNullException.ThrowIfNull(searchChoices);
        ArgumentNullException.ThrowIfNull(screenHost);

        _connection = connection;
        _languages = languages;
        _clipboard = clipboard;
        _webBrowser = webBrowser;
        _timeProvider = timeProvider;
        _photoDrops = photoDrops;
        _photoPreparer = photoPreparer;
        _searchChoices = searchChoices;
        _screenHost = screenHost;
        _uiContext = SynchronizationContext.Current;
        _connection.Notifications.SanctionApplied += HandleSanctionApplied;
    }

    public MatchViewModel? ShownMatch { get; private set; }

    public SceneBackdrop ShownBackdrop => _currentScreen?.Backdrop ?? SceneBackdrop.None;

    public bool HasOpenDialog => _currentScreen?.Dialogs.Any(dialog => dialog.IsOpen) == true;

    public event EventHandler? GameExitRequested;

    public void ShowLogin()
    {
        OpenLogin(string.Empty);
    }

    public void ReturnToLogin(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);

        OpenLogin(identifier);
    }

    public void ShowLoginCode(PendingVerification pendingVerification, string identifier)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);
        ArgumentNullException.ThrowIfNull(identifier);

        var loginCodeViewModel = new LoginCodeViewModel(
            pendingVerification,
            identifier,
            _languages,
            _connection.Accounts,
            this,
            _timeProvider);
        var loginCodeView = new LoginCodeView(loginCodeViewModel);
        ShowScreen(loginCodeView, loginCodeViewModel);
    }

    public void ShowMainMenu(LoggedInSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        MainMenuScreen mainMenu = OpenMainMenu(session);
        _ = RunSafely(ReturnOnceConnected(mainMenu));
    }

    public void ShowRegistration()
    {
        var registrationViewModel = new RegistrationViewModel(
            _languages,
            _connection.Registrations,
            _timeProvider,
            this);
        var registrationView = new RegistrationView(registrationViewModel);
        ShowScreen(registrationView);
    }

    public void ShowEmailVerification(PendingAccount pendingAccount)
    {
        ArgumentNullException.ThrowIfNull(pendingAccount);

        var emailVerificationViewModel = new EmailVerificationViewModel(
            pendingAccount,
            _connection.Registrations,
            this);
        var emailVerificationView = new EmailVerificationView(emailVerificationViewModel);
        ShowScreen(emailVerificationView);
    }

    public void ShowLoginAfterVerification(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);

        LoginViewModel loginViewModel = OpenLogin(identifier);
        loginViewModel.ShowAccountVerified(identifier);
    }

    public void ExitGame()
    {
        GameExitRequested?.Invoke(this, EventArgs.Empty);
    }

    public bool ShouldHoldGameExit()
    {
        bool isOwnPlayInProgress = ShownMatch?.IsOwnPlayInProgress == true;
        bool isVersusShown = _skipVersusCountdown is not null;
        bool isOwnMatchStarting = isVersusShown && _joinedMatchViewModels?.MatchPlay.IsMatchOver == false;
        bool isOwnMatchOnScreen = isOwnPlayInProgress || isOwnMatchStarting;
        return isOwnMatchOnScreen && !_isGameExitConfirmed;
    }

    public void OpenMatchExitConfirmation()
    {
        _skipVersusCountdown?.Invoke();
        if (ShownMatch is null)
        {
            return;
        }

        _ = RunSafely(ShownMatch.OpenExitConfirmation());
    }

    public void DismissTopmost()
    {
        if (_currentScreen is not IDismissibleScreen dismissibleScreen)
        {
            return;
        }

        dismissibleScreen.DismissTopmost();
    }

    public void AcceptTopmost()
    {
        if (_currentScreen is not IAcceptingScreen acceptingScreen)
        {
            return;
        }

        _ = RunSafely(acceptingScreen.AcceptTopmost());
    }

    public void Dispose()
    {
        _connection.Notifications.SanctionApplied -= HandleSanctionApplied;
        DisposeViewModelsExcept(Array.Empty<IDisposable>());
    }

    private LoginViewModel OpenLogin(string identifier)
    {
        _languages.RestoreDeviceLanguage();
        var loginViewModel = new LoginViewModel(_languages, _connection.Accounts, this, _timeProvider)
        {
            Identifier = identifier,
        };
        var loginView = new LoginView(loginViewModel);
        ShowScreen(loginView);
        return loginViewModel;
    }

    private void ShowScreen(ScreenView screen, params IDisposable[] screenViewModels)
    {
        ShownMatch = null;
        _skipVersusCountdown = null;
        _screenHost.ShowScreen(screen);
        _currentScreen = screen;
        DisposeViewModelsExcept(screenViewModels);
        _screenViewModels.AddRange(screenViewModels);
    }

    private void DisposeViewModelsExcept(IReadOnlyCollection<IDisposable> keptViewModels)
    {
        IEnumerable<IDisposable> leftViewModels = _screenViewModels.Except(keptViewModels);
        foreach (IDisposable viewModel in leftViewModels)
        {
            viewModel.Dispose();
        }

        _screenViewModels.Clear();
    }

    private MainMenuScreen OpenMainMenu(LoggedInSession session)
    {
        var profilePhotos = new ProfilePhotoCache(session, _connection.Profiles);
        var privateRoomViewModel = new PrivateRoomViewModel(
            session,
            _connection.Rooms,
            _connection.RoomInvitations,
            _clipboard,
            profilePhotos,
            _timeProvider);
        EventHandler endSession = (_, _) => EndExpiredSession(session);
        privateRoomViewModel.SessionEnded += endSession;
        privateRoomViewModel.Invitation.SessionEnded += endSession;
        EventHandler lockAccount = (_, _) => EndLockedSession(session);
        EventHandler leaveSession = (_, _) => LeaveSession(session);
        EventHandler stopNotifications = (_, _) => _connection.Notifications.Abort();
        EventHandler<ChallengeRequestedEventArgs> challengeFriend = (_, e) => ChallengeFriend(privateRoomViewModel, e.Friend);
        var settingsViewModel = new SettingsViewModel(
            session,
            _connection.AccountSettings,
            _connection.TwoFactor,
            _connection.Profiles,
            _photoDrops,
            _photoPreparer,
            _languages,
            _timeProvider);
        settingsViewModel.LogoutStarted += stopNotifications;
        settingsViewModel.LoggedOut += leaveSession;
        settingsViewModel.SessionEnded += endSession;
        settingsViewModel.AccountLocked += lockAccount;
        var ownAvatarViewModel = new OwnAvatarViewModel(
            session,
            _connection.Profiles,
            profilePhotos,
            settingsViewModel.ProfileEdit);
        var leaderboardViewModel = new LeaderboardViewModel(session, _connection.Leaderboard, profilePhotos);
        leaderboardViewModel.SessionExpired += endSession;
        var friendsPanel = new FriendsPanelViewModel(
            session,
            _connection.Friends,
            _connection.Chat,
            _connection.Conversations,
            _connection.Notifications,
            _clipboard,
            _timeProvider);
        friendsPanel.Actions.ChallengeRequested += challengeFriend;
        var playerCardActions = new PlayerCardActionsViewModel(
            session,
            _connection.Friends,
            friendsPanel,
            _timeProvider);
        playerCardActions.ChallengeRequested += challengeFriend;
        var playerCardViewModel = new PlayerCardViewModel(
            session,
            _connection.Profiles,
            settingsViewModel.ProfileEdit,
            playerCardActions,
            new OpenLinkDialogViewModel(_webBrowser));
        playerCardViewModel.SessionEnded += endSession;
        var matchHistoryViewModel = new MatchHistoryViewModel(session, _connection.MatchHistory, _timeProvider);
        matchHistoryViewModel.SessionExpired += endSession;
        var reportDialogViewModel = new ReportDialogViewModel(session, _connection.Reports);
        var mainMenuViewModel = new MainMenuViewModel(
            session,
            _connection.Notifications,
            _connection.Matches,
            leaderboardViewModel,
            matchHistoryViewModel,
            _timeProvider);
        mainMenuViewModel.MatchResumed += HandleMatchResumed;
        mainMenuViewModel.SessionEnded += endSession;
        mainMenuViewModel.SessionLeft += leaveSession;
        EventHandler<PasswordChangedEventArgs> watchOngoingMatch = (_, _) => WatchOngoingMatch(mainMenuViewModel);
        settingsViewModel.PasswordChange.PasswordChanged += watchOngoingMatch;
        EventHandler watchAfterLostOutcome = (_, _) => WatchOngoingMatch(mainMenuViewModel);
        settingsViewModel.PasswordChange.OutcomeLost += watchAfterLostOutcome;
        var matchSearchViewModel = new MatchSearchViewModel(
            session,
            _connection.Matchmaking,
            _searchChoices,
            _timeProvider);
        matchSearchViewModel.MatchFound += HandleMatchFound;
        EventHandler reportUnfinishedMatch = (_, _) => ReportUnfinishedMatch(mainMenuViewModel);
        matchSearchViewModel.UnfinishedMatchReported += reportUnfinishedMatch;
        EventHandler showReportedRoom = (_, _) => ShowReportedRoom(privateRoomViewModel, matchSearchViewModel);
        matchSearchViewModel.OwnRoomReported += showReportedRoom;
        matchSearchViewModel.SessionEnded += endSession;
        EventHandler restoreSearch = (_, _) => RestoreSearch(matchSearchViewModel);
        mainMenuViewModel.Reconnected += restoreSearch;
        EventHandler restoreOwnRoom = (_, _) => RestoreRoomAfterReconnection(privateRoomViewModel);
        mainMenuViewModel.Reconnected += restoreOwnRoom;
        EventHandler watchAfterRoomGone = (_, _) => WatchOngoingMatch(mainMenuViewModel);
        privateRoomViewModel.RoomGone += watchAfterRoomGone;
        EventHandler clearConnectionStatus = (_, _) => matchSearchViewModel.ClearConnectionStatus();
        mainMenuViewModel.OngoingMatchFound += clearConnectionStatus;
        EventHandler showMissedMatch = (_, _) => ShowMissedMatch(
            mainMenuViewModel,
            matchSearchViewModel,
            privateRoomViewModel);
        mainMenuViewModel.MatchMissed += showMissedMatch;
        EventHandler refreshChoiceText = (_, _) => matchSearchViewModel.RefreshChoiceText();
        settingsViewModel.Language.LanguageChanged += refreshChoiceText;
        var mainMenuView = new MainMenuView(
            mainMenuViewModel,
            friendsPanel,
            matchSearchViewModel,
            privateRoomViewModel,
            settingsViewModel,
            leaderboardViewModel,
            playerCardViewModel,
            matchHistoryViewModel,
            reportDialogViewModel,
            ownAvatarViewModel);
        ShowScreen(
            mainMenuView,
            mainMenuViewModel,
            friendsPanel,
            matchSearchViewModel,
            privateRoomViewModel,
            settingsViewModel);
        _loggedInSession = session;
        _ = RunSafely(friendsPanel.LoadAll());
        _ = RunSafely(ownAvatarViewModel.Load());
        return new MainMenuScreen(mainMenuViewModel, matchSearchViewModel, privateRoomViewModel);
    }

    private void EndExpiredSession(LoggedInSession endedSession)
    {
        if (endedSession != _loggedInSession)
        {
            return;
        }

        LoginViewModel loginViewModel = ReturnToLogin(endedSession);
        loginViewModel.ShowSessionEnded(endedSession);
    }

    private void EndLockedSession(LoggedInSession endedSession)
    {
        if (endedSession != _loggedInSession)
        {
            return;
        }

        LoginViewModel loginViewModel = ReturnToLogin(endedSession);
        loginViewModel.ShowTooManyAttempts();
    }

    private LoginViewModel ReturnToLogin(LoggedInSession endedSession)
    {
        string identifier = endedSession.IsGuest ? string.Empty : endedSession.Nickname;
        _loggedInSession = null;
        _connection.Notifications.Disconnect();
        return OpenLogin(identifier);
    }

    private void LeaveSession(LoggedInSession leftSession)
    {
        if (leftSession != _loggedInSession)
        {
            return;
        }

        _loggedInSession = null;
        _connection.Notifications.Abort();
        ShowLogin();
    }

    private void HandleSanctionApplied(object? sender, SanctionAppliedEventArgs e)
    {
        if (e.Reach != SanctionReach.Account)
        {
            return;
        }

        Action endSanctionedSession = () => EndSanctionedSession(e);
        UiThread.Run(_uiContext, endSanctionedSession);
    }

    private void EndSanctionedSession(SanctionAppliedEventArgs sanction)
    {
        if (_loggedInSession is null)
        {
            return;
        }

        LoggedInSession endedSession = _loggedInSession;
        _loggedInSession = null;
        _connection.Notifications.Disconnect();
        LoginViewModel loginViewModel = OpenLogin(string.Empty);
        loginViewModel.ShowSanction(endedSession, sanction, _timeProvider);
    }

    private void HandleMatchResumed(object? sender, MatchResumedEventArgs e)
    {
        if (_loggedInSession is null)
        {
            return;
        }

        RejoinedMatch rejoinedMatch = e.RejoinedMatch;
        var joinedMatch = new JoinedMatch(_loggedInSession, rejoinedMatch.FoundMatch);
        JoinedMatchViewModelSet joinedMatchViewModels = CreateJoinedMatchViewModels(joinedMatch);
        _joinedMatch = joinedMatch;
        _joinedMatchViewModels = joinedMatchViewModels;
        ShowMatch(joinedMatch, joinedMatchViewModels);
        joinedMatchViewModels.Connection.TrackRejoinedPlayers(rejoinedMatch);
        joinedMatchViewModels.MatchPlay.ApplyRejoinedMatch(rejoinedMatch);
        _ = RunSafely(joinedMatchViewModels.Connection.CatchUpOnEntry());
    }

    private JoinedMatchViewModelSet CreateJoinedMatchViewModels(JoinedMatch joinedMatch)
    {
        var matchChatViewModel = new MatchChatViewModel(joinedMatch, _connection.Chat, _timeProvider);
        var matchPlayViewModel = new MatchPlayViewModel(joinedMatch, _connection.Matches, _timeProvider);
        var matchAbandonmentViewModel = new MatchAbandonmentViewModel(
            joinedMatch,
            matchPlayViewModel,
            _connection.Matches,
            _timeProvider);
        matchAbandonmentViewModel.GameExitRequested += HandleGameExitRequested;
        var matchConnectionViewModel = new MatchConnectionViewModel(
            joinedMatch,
            matchPlayViewModel,
            _connection.Notifications,
            _connection.Matches,
            _timeProvider);
        matchConnectionViewModel.ReturnToMenuRequested += HandleReturnToMenuRequested;
        EventHandler endSession = (_, _) => EndExpiredSession(joinedMatch.Session);
        matchConnectionViewModel.SessionEnded += endSession;
        var matchDrawViewModel = new MatchDrawViewModel(
            joinedMatch,
            matchPlayViewModel,
            _connection.Matches,
            _timeProvider);
        var reportDialogViewModel = new ReportDialogViewModel(joinedMatch.Session, _connection.Reports);
        return new JoinedMatchViewModelSet(
            matchChatViewModel,
            matchAbandonmentViewModel,
            matchPlayViewModel,
            matchConnectionViewModel,
            matchDrawViewModel,
            reportDialogViewModel);
    }

    private void HandleMatchFound(object? sender, MatchFoundEventArgs e)
    {
        if (_loggedInSession is null)
        {
            return;
        }

        var joinedMatch = new JoinedMatch(_loggedInSession, e);
        ShowVersus(joinedMatch);
    }

    private void ShowVersus(JoinedMatch joinedMatch)
    {
        JoinedMatchViewModelSet joinedMatchViewModels = CreateJoinedMatchViewModels(joinedMatch);
        var versusViewModel = new VersusViewModel(joinedMatch, _timeProvider);
        versusViewModel.CountdownFinished += HandleCountdownFinished;
        var profilePhotos = new ProfilePhotoCache(joinedMatch.Session, _connection.Profiles);
        _ = RunSafely(versusViewModel.ShowPhotos(profilePhotos));
        var versusView = new VersusView(versusViewModel);
        ShowScreen(
            versusView,
            versusViewModel,
            joinedMatchViewModels.Chat,
            joinedMatchViewModels.Abandonment,
            joinedMatchViewModels.MatchPlay,
            joinedMatchViewModels.Connection,
            joinedMatchViewModels.Draw);
        _joinedMatch = joinedMatch;
        _joinedMatchViewModels = joinedMatchViewModels;
        _skipVersusCountdown = versusViewModel.SkipCountdown;
        joinedMatchViewModels.Connection.EnsureConnected();
    }

    private void HandleReturnToMenuRequested(object? sender, EventArgs e)
    {
        if (_loggedInSession is null)
        {
            return;
        }

        MainMenuScreen mainMenu = OpenMainMenu(_loggedInSession);
        _ = RunSafely(WatchOnceConnected(mainMenu));
    }

    private void HandleGameExitRequested(object? sender, EventArgs e)
    {
        _isGameExitConfirmed = true;
        ExitGame();
    }

    private void HandleSearchAgainRequested(object? sender, EventArgs e)
    {
        if (_loggedInSession is null || _loggedInSession.IsGuest)
        {
            return;
        }

        MainMenuScreen mainMenu = OpenMainMenu(_loggedInSession);
        _ = RunSafely(SearchOnceConnected(mainMenu));
    }

    private static async Task ReturnOnceConnected(MainMenuScreen mainMenu)
    {
        await mainMenu.Menu.ConnectNotifications();
        RestoreOwnRoom(mainMenu.PrivateRoom);
        await mainMenu.Menu.ReturnToOngoingMatch();
    }

    private static async Task WatchOnceConnected(MainMenuScreen mainMenu)
    {
        await mainMenu.Menu.RestoreNotifications();
        RestoreOwnRoom(mainMenu.PrivateRoom);
        await mainMenu.Menu.WatchOngoingMatch();
    }

    private static async Task SearchOnceConnected(MainMenuScreen mainMenu)
    {
        await mainMenu.Menu.RestoreNotifications();
        RestoreOwnRoom(mainMenu.PrivateRoom);
        await mainMenu.Search.StartSearch();
    }

    private static void ShowMissedMatch(
        MainMenuViewModel mainMenu,
        MatchSearchViewModel search,
        PrivateRoomViewModel privateRoom)
    {
        if (search.IsSearching || privateRoom.IsInRoom)
        {
            return;
        }

        _ = RunSafely(mainMenu.ShowMissedMatch());
    }

    private static void WatchOngoingMatch(MainMenuViewModel mainMenu)
    {
        _ = RunSafely(mainMenu.WatchOngoingMatch());
    }

    private static void ReportUnfinishedMatch(MainMenuViewModel mainMenu)
    {
        _ = RunSafely(mainMenu.ReportUnfinishedMatch());
    }

    private static void ShowReportedRoom(
        PrivateRoomViewModel privateRoomViewModel,
        MatchSearchViewModel matchSearchViewModel)
    {
        _ = RunSafely(RestoreReportedRoom(privateRoomViewModel, matchSearchViewModel));
    }

    private static async Task RestoreReportedRoom(
        PrivateRoomViewModel privateRoomViewModel,
        MatchSearchViewModel matchSearchViewModel)
    {
        await privateRoomViewModel.RestoreOwnRoom();
        if (privateRoomViewModel.IsInRoom)
        {
            matchSearchViewModel.ClearInRoomStatus();
        }
    }

    private static void RestoreSearch(MatchSearchViewModel matchSearchViewModel)
    {
        _ = RunSafely(matchSearchViewModel.RestoreSearch());
    }

    private static void RestoreOwnRoom(PrivateRoomViewModel privateRoomViewModel)
    {
        _ = RunSafely(privateRoomViewModel.RestoreOwnRoom());
    }

    private static void RestoreRoomAfterReconnection(PrivateRoomViewModel privateRoomViewModel)
    {
        _ = RunSafely(privateRoomViewModel.RestoreAfterReconnection());
    }

    private static void ChallengeFriend(PrivateRoomViewModel privateRoom, PlayerTag friend)
    {
        _ = RunSafely(privateRoom.ChallengeFriend(friend));
    }

    private void HandleCountdownFinished(object? sender, EventArgs e)
    {
        if (_joinedMatch is null || _joinedMatchViewModels is null)
        {
            return;
        }

        ShowMatch(_joinedMatch, _joinedMatchViewModels);
    }

    private void ShowMatch(JoinedMatch joinedMatch, JoinedMatchViewModelSet joinedMatchViewModels)
    {
        var matchViewModel = new MatchViewModel(
            joinedMatch,
            joinedMatchViewModels.Abandonment,
            joinedMatchViewModels.MatchPlay,
            _timeProvider);
        matchViewModel.MatchEnd.ReturnToMenuRequested += HandleReturnToMenuRequested;
        matchViewModel.MatchEnd.SearchAgainRequested += HandleSearchAgainRequested;
        matchViewModel.FollowConnection(joinedMatchViewModels.Connection);
        matchViewModel.FollowDraw(joinedMatchViewModels.Draw);
        var matchView = new MatchView(matchViewModel, joinedMatchViewModels);
        ShowScreen(
            matchView,
            joinedMatchViewModels.Chat,
            joinedMatchViewModels.Abandonment,
            joinedMatchViewModels.MatchPlay,
            joinedMatchViewModels.Connection,
            joinedMatchViewModels.Draw,
            matchViewModel);
        ShownMatch = matchViewModel;
    }

    private static async Task RunSafely(Task task)
    {
        try
        {
            await task;
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("A screen task ended after the screen was closed.", ex);
        }
    }

    private sealed record MainMenuScreen(
        MainMenuViewModel Menu,
        MatchSearchViewModel Search,
        PrivateRoomViewModel PrivateRoom);
}
