using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Networking;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Screens.Login;
using Bastion.Client.Screens.MainMenu;
using Bastion.Client.Screens.MainMenu.Chat;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Screens.MainMenu.History;
using Bastion.Client.Screens.MainMenu.Leaderboard;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Screens.Registration;
using Bastion.Client.Screens.Reports;
using log4net;

namespace Bastion.Client.Screens;

public sealed class Navigator : INavigator, IDisposable
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(Navigator));

    private readonly ServerConnection _connection;
    private readonly LocalServiceSet _localServices;
    private readonly IScreenHost _screenHost;
    private readonly List<IDisposable> _screenViewModels;
    private readonly SynchronizationContext? _uiContext;
    private ScreenView? _currentScreen;
    private LoggedInSession? _loggedInSession;
    private JoinedMatch? _joinedMatch;
    private JoinedMatchViewModelSet? _joinedMatchViewModels;
    private MatchSearchViewModel? _shownMatchSearch;
    private PrivateRoomViewModel? _shownPrivateRoom;

    public Navigator(ServerConnection connection, LocalServiceSet localServices, IScreenHost screenHost)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(localServices);
        ArgumentNullException.ThrowIfNull(screenHost);

        _connection = connection;
        _localServices = localServices;
        _screenHost = screenHost;
        _screenViewModels = [];
        _uiContext = SynchronizationContext.Current;
        _connection.Notifications.SanctionApplied += HandleSanctionApplied;
    }

    public MatchViewModel? ShownMatch { get; private set; }

    public void ShowLogin()
    {
        OpenLogin();
    }

    public void ShowLoginCode(PendingVerification pendingVerification)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);

        var loginServices = new LoginServices(_localServices.Languages, _connection.Accounts);
        var loginCodeViewModel = new LoginCodeViewModel(pendingVerification, loginServices, this);
        var loginCodeView = new LoginCodeView(loginCodeViewModel);
        ShowScreen(loginCodeView);
    }

    public void ShowMainMenu(LoggedInSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        MainMenuViewModel mainMenuViewModel = OpenMainMenu(session);
        _ = RunSafely(mainMenuViewModel.ConnectNotifications());
        _ = RunSafely(mainMenuViewModel.ReturnToOngoingMatch());
    }

    public void ShowRegistration()
    {
        var registrationServices = new RegistrationServices(
            _localServices.Languages,
            _connection.Registrations,
            _localServices.TimeProvider);
        var registrationViewModel = new RegistrationViewModel(registrationServices, this);
        var registrationView = new RegistrationView(registrationViewModel, _localServices.Languages);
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

        LoginViewModel loginViewModel = OpenLogin();
        loginViewModel.ShowAccountVerified(identifier);
    }

    public void ReceiveEscapeKey()
    {
        if (_currentScreen is not IEscapeKeyReceiver receiver)
        {
            return;
        }

        receiver.ReceiveEscapeKey();
    }

    public void Dispose()
    {
        _connection.Notifications.SanctionApplied -= HandleSanctionApplied;
        DisposeViewModelsExcept(Array.Empty<IDisposable>());
    }

    private LoginViewModel OpenLogin()
    {
        var loginViewModel = new LoginViewModel(_localServices.Languages, _connection.Accounts, this);
        var loginView = new LoginView(loginViewModel, _localServices.Languages);
        ShowScreen(loginView);
        return loginViewModel;
    }

    private void ShowScreen(ScreenView screen, params IDisposable[] screenViewModels)
    {
        ShownMatch = null;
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

    private MainMenuViewModel OpenMainMenu(LoggedInSession session)
    {
        var mainMenuServices = new MainMenuServices(
            _connection.Notifications,
            _connection.Matches,
            _localServices.TimeProvider);
        var privateRoomServices = new PrivateRoomServices(
            _connection.Rooms,
            _localServices.Clipboard,
            _localServices.TimeProvider)
        {
            Invitations = _connection.RoomInvitations,
        };
        var privateRoomViewModel = new PrivateRoomViewModel(session, privateRoomServices);
        _shownPrivateRoom = privateRoomViewModel;
        var settingsServices = new SettingsServices(
            _connection.AccountSettings,
            _connection.TwoFactor,
            _connection.Profiles)
        {
            PhotoTools = _localServices.PhotoTools,
        };
        var settingsViewModel = new SettingsViewModel(session, settingsServices);
        settingsViewModel.LoggedOut += HandleLoggedOut;
        settingsViewModel.SessionEnded += HandleSessionExpired;
        var leaderboardViewModel = new LeaderboardViewModel(session, _connection.Leaderboard);
        leaderboardViewModel.SessionExpired += HandleSessionExpired;
        var playerCardActions = new PlayerCardActionsViewModel(session, _connection.Friends);
        playerCardActions.ChallengeRequested += HandleChallengeRequested;
        var playerCardViewModel = new PlayerCardViewModel(
            session,
            _connection.Profiles,
            settingsViewModel.ProfileEdit,
            playerCardActions);
        playerCardViewModel.SessionEnded += HandleSessionExpired;
        var matchHistoryViewModel = new MatchHistoryViewModel(session, _connection.MatchHistory);
        matchHistoryViewModel.SessionExpired += HandleSessionExpired;
        var mainMenuViewModel = new MainMenuViewModel(session, mainMenuServices)
        {
            PrivateRoom = privateRoomViewModel,
            Settings = settingsViewModel,
            Leaderboard = leaderboardViewModel,
            PlayerCard = playerCardViewModel,
            MatchHistory = matchHistoryViewModel,
            ReportDialog = new ReportDialogViewModel(session, _connection.Reports),
        };
        mainMenuViewModel.MatchResumed += HandleMatchResumed;
        mainMenuViewModel.SessionEnded += HandleSessionExpired;
        var chatClients = new ChatClientSet(_connection.Chat, _connection.Conversations, _connection.Notifications);
        var clients = new SocialClientSet(_connection.Friends, chatClients);
        var friendsPanel = new FriendsPanelViewModel(session, clients, _localServices);
        friendsPanel.Actions.ChallengeRequested += HandleChallengeRequested;
        var matchSearchViewModel = new MatchSearchViewModel(
            session,
            _connection.Matchmaking,
            _localServices.SearchChoices,
            _localServices.TimeProvider);
        matchSearchViewModel.MatchFound += HandleMatchFound;
        _shownMatchSearch = matchSearchViewModel;
        var mainMenuView = new MainMenuView(mainMenuViewModel, friendsPanel, matchSearchViewModel);
        ShowScreen(
            mainMenuView,
            mainMenuViewModel,
            friendsPanel,
            matchSearchViewModel,
            privateRoomViewModel,
            settingsViewModel);
        _loggedInSession = session;
        _ = RunSafely(friendsPanel.LoadAll());
        _ = RunSafely(privateRoomViewModel.RestoreOwnRoom());
        return mainMenuViewModel;
    }

    private void HandleSessionExpired(object? sender, EventArgs e)
    {
        if (_loggedInSession is null)
        {
            return;
        }

        _loggedInSession = null;
        _connection.Notifications.Disconnect();
        LoginViewModel loginViewModel = OpenLogin();
        loginViewModel.ShowSessionEnded();
    }

    private void HandleLoggedOut(object? sender, EventArgs e)
    {
        if (_loggedInSession is null)
        {
            return;
        }

        _loggedInSession = null;
        _connection.Notifications.Disconnect();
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

        _loggedInSession = null;
        _connection.Notifications.Disconnect();
        LoginViewModel loginViewModel = OpenLogin();
        loginViewModel.ShowSanction(sanction, _localServices.TimeProvider);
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
    }

    private JoinedMatchViewModelSet CreateJoinedMatchViewModels(JoinedMatch joinedMatch)
    {
        var matchChatViewModel = new MatchChatViewModel(joinedMatch, _connection.Chat, _localServices.TimeProvider);
        var matchAbandonmentViewModel = new MatchAbandonmentViewModel(joinedMatch, _connection.Matches);
        matchAbandonmentViewModel.ReturnToMenuRequested += HandleReturnToMenuRequested;
        var matchPlayViewModel = new MatchPlayViewModel(joinedMatch, _connection.Matches, _localServices.TimeProvider);
        var connectionServices = new MatchConnectionServices(
            _connection.Notifications,
            _connection.Matches,
            _localServices.TimeProvider);
        var matchConnectionViewModel = new MatchConnectionViewModel(
            joinedMatch,
            matchPlayViewModel,
            connectionServices);
        matchConnectionViewModel.ReturnToMenuRequested += HandleReturnToMenuRequested;
        matchConnectionViewModel.SessionEnded += HandleSessionExpired;
        var matchDrawViewModel = new MatchDrawViewModel(joinedMatch, matchPlayViewModel, connectionServices);
        return new JoinedMatchViewModelSet(matchChatViewModel, matchAbandonmentViewModel, matchPlayViewModel)
        {
            Connection = matchConnectionViewModel,
            Draw = matchDrawViewModel,
            ReportDialog = new ReportDialogViewModel(joinedMatch.Session, _connection.Reports),
        };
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
        var versusViewModel = new VersusViewModel(joinedMatch, _localServices.TimeProvider);
        versusViewModel.CountdownFinished += HandleCountdownFinished;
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
    }

    private void HandleReturnToMenuRequested(object? sender, EventArgs e)
    {
        if (_loggedInSession is null)
        {
            return;
        }

        OpenMainMenu(_loggedInSession);
    }

    private void HandleSearchAgainRequested(object? sender, EventArgs e)
    {
        if (_loggedInSession is null || _loggedInSession.IsGuest)
        {
            return;
        }

        OpenMainMenu(_loggedInSession);
        if (_shownMatchSearch is null)
        {
            return;
        }

        _ = RunSafely(_shownMatchSearch.StartSearch());
    }

    private void HandleChallengeRequested(object? sender, ChallengeRequestedEventArgs e)
    {
        if (_shownPrivateRoom is null)
        {
            return;
        }

        _ = RunSafely(_shownPrivateRoom.ChallengeFriend(e.Friend));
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
            joinedMatchViewModels.MatchPlay);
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
}
