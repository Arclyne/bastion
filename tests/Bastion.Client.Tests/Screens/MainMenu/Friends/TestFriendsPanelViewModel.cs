using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Screens;
using Bastion.Client.Screens.MainMenu.Chat;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Friends;

public sealed class TestFriendsPanelViewModel
{
    private const string SessionToken = "session-token";
    private const string OwnNickname = "marta_muros";
    private const string GuestNickname = "Guest#7";
    private const string PreferredLanguage = "es-MX";
    private const int NoLoads = 0;
    private const int OneLoad = 1;

    private static readonly DateTimeOffset _now = new DateTimeOffset(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeNotificationClient _notifications = new FakeNotificationClient();
    private readonly FakeClipboard _clipboard = new FakeClipboard();
    private readonly FakeFriendClient _friends = new FakeFriendClient();
    private readonly FakeConversationClient _conversations = new FakeConversationClient();
    private readonly LoggedInSession _session = new LoggedInSession(SessionToken, OwnNickname, PreferredLanguage);
    private readonly SocialClientSet _clients;
    private readonly LocalServiceSet _localServices;

    public TestFriendsPanelViewModel()
    {
        var chatClient = new FakeChatClient();
        var chatClients = new ChatClientSet(chatClient, _conversations, _notifications);
        _clients = new SocialClientSet(_friends, chatClients);
        var languages = new FakeLanguageService();
        var timeProvider = new ManualTimeProvider(_now);
        _localServices = new LocalServiceSet(languages, _clipboard, timeProvider)
        {
            PhotoTools = PhotoToolsSampleFactory.Create(),
            SearchChoices = new FakeSearchChoiceStore(),
        };
    }

    [Fact]
    public void Constructor_Created_SubscribesToNotifications()
    {
        Func<FriendsPanelViewModel> createViewModel = () => new FriendsPanelViewModel(
            _session,
            _clients,
            _localServices);

        using FriendsPanelViewModel viewModel = InlineUiContext.CreateViewModel(createViewModel);

        bool hasSubscribers = _notifications.HasAnySubscribers();
        Assert.True(hasSubscribers);
    }

    [Fact]
    public void Dispose_Subscribed_RemovesEveryNotificationHandler()
    {
        FriendsPanelViewModel viewModel = CreateViewModel();

        viewModel.Dispose();

        bool hasSubscribers = _notifications.HasAnySubscribers();
        Assert.False(hasSubscribers);
    }

    [Fact]
    public void CopyOwnCode_ClipboardAvailable_MarksCodeCopied()
    {
        using FriendsPanelViewModel viewModel = CreateViewModel();

        viewModel.CopyOwnCode();

        Assert.True(viewModel.IsCodeCopied);
    }

    [Fact]
    public void CopyOwnCode_ClipboardUnavailable_LeavesCodeNotCopied()
    {
        using FriendsPanelViewModel viewModel = CreateViewModel();
        _clipboard.CanCopyText = false;

        viewModel.CopyOwnCode();

        Assert.False(viewModel.IsCodeCopied);
    }

    [Fact]
    public async Task LoadFriends_GuestAccount_MarksLoadFailed()
    {
        using FriendsPanelViewModel viewModel = CreateViewModel();
        _friends.ListFailure = CreateRejection(FriendshipRejection.GuestAccount);

        await viewModel.LoadFriends();

        Assert.True(viewModel.HasLoadFailed);
    }

    [Fact]
    public async Task LoadAll_GuestSession_LoadsNoFriendsRequestsOrConversations()
    {
        var guestSession = new LoggedInSession(SessionToken, GuestNickname, PreferredLanguage)
        {
            IsGuest = true,
        };
        using FriendsPanelViewModel viewModel = CreateViewModel(guestSession);

        await viewModel.LoadAll();

        int loadCount = _friends.ListCount + _friends.RequestsCount + _conversations.ListCount;
        Assert.Equal(NoLoads, loadCount);
    }

    [Fact]
    public async Task LoadAll_RegisteredSession_LoadsFriendsRequestsAndConversations()
    {
        using FriendsPanelViewModel viewModel = CreateViewModel();
        _friends.ListFailure = new ServerUnreachableException();
        _friends.RequestsFailure = new ServerUnreachableException();
        _conversations.ListFailure = new ServerUnreachableException();
        (int, int, int) expectedLoads = (OneLoad, OneLoad, OneLoad);

        await viewModel.LoadAll();

        Assert.Equal(expectedLoads, (_friends.ListCount, _friends.RequestsCount, _conversations.ListCount));
    }

    [Fact]
    public void SanctionApplied_ChatSanction_MutesTheLobbyChat()
    {
        using FriendsPanelViewModel viewModel = CreateViewModel();
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Chat, _now.UtcDateTime.AddDays(1));

        _notifications.RaiseSanctionApplied(sanction);

        Assert.True(viewModel.Chat.LobbyChat.IsMuted);
    }

    [Fact]
    public void SanctionApplied_ChatSanction_MutesThePrivateConversation()
    {
        using FriendsPanelViewModel viewModel = CreateViewModel();
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Chat, _now.UtcDateTime.AddDays(1));

        _notifications.RaiseSanctionApplied(sanction);

        Assert.True(viewModel.Chat.PrivateConversation.IsMuted);
    }

    [Fact]
    public void SanctionApplied_AccountSanction_LeavesTheChatAsItWas()
    {
        using FriendsPanelViewModel viewModel = CreateViewModel();
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Account, _now.UtcDateTime.AddDays(7));

        _notifications.RaiseSanctionApplied(sanction);

        Assert.False(viewModel.Chat.LobbyChat.IsMuted);
    }

    private FriendsPanelViewModel CreateViewModel()
    {
        return CreateViewModel(_session);
    }

    private FriendsPanelViewModel CreateViewModel(LoggedInSession session)
    {
        Func<FriendsPanelViewModel> createViewModel = () => new FriendsPanelViewModel(
            session,
            _clients,
            _localServices);
        return InlineUiContext.CreateViewModel(createViewModel);
    }

    private static FriendshipRejectedException CreateRejection(FriendshipRejection rejection)
    {
        var cause = new InvalidOperationException();
        return new FriendshipRejectedException(rejection, cause);
    }
}
