using System;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Screens;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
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

    private static readonly DateTimeOffset _now = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeNotificationClient _notifications = new();
    private readonly IClipboard _clipboard = Substitute.For<IClipboard>();
    private readonly IFriendClient _friends = Substitute.For<IFriendClient>();
    private readonly FakeConversationClient _conversations = new();
    private readonly LoggedInSession _session = new(SessionToken, OwnNickname, PreferredLanguage);
    private readonly FakeChatClient _chat = new();
    private readonly ManualTimeProvider _timeProvider = new(_now);

    public TestFriendsPanelViewModel()
    {
        _clipboard.CanCopyText.Returns(true);
    }

    [Fact]
    public void Constructor_Created_SubscribesToNotifications()
    {
        Func<FriendsPanelViewModel> createViewModel = () => new FriendsPanelViewModel(
            _session,
            _friends,
            _chat,
            _conversations,
            _notifications,
            _clipboard,
            _timeProvider);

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
        _clipboard.CanCopyText.Returns(false);

        viewModel.CopyOwnCode();

        Assert.False(viewModel.IsCodeCopied);
    }

    [Fact]
    public async Task LoadFriends_GuestAccount_MarksLoadFailed()
    {
        using FriendsPanelViewModel viewModel = CreateViewModel();
        _friends.ListFriends(default!).ThrowsForAnyArgs(CreateRejection(FriendshipRejection.GuestAccount));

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

        int loadCount = _friends.ReceivedCalls().Count() + _conversations.ListCount;
        Assert.Equal(NoLoads, loadCount);
    }

    [Fact]
    public async Task LoadAll_RegisteredSession_LoadsFriendsRequestsAndConversations()
    {
        using FriendsPanelViewModel viewModel = CreateViewModel();
        _friends.ListFriends(default!).ThrowsForAnyArgs(new ServerUnreachableException());
        _friends.ListFriendRequests(default!).ThrowsForAnyArgs(new ServerUnreachableException());
        _conversations.ListFailure = new ServerUnreachableException();
        (int, int, int) expectedLoads = (OneLoad, OneLoad, OneLoad);

        await viewModel.LoadAll();

        (int, int, int) loads = (
            CountCalls(nameof(IFriendClient.ListFriends)),
            CountCalls(nameof(IFriendClient.ListFriendRequests)),
            _conversations.ListCount);
        Assert.Equal(expectedLoads, loads);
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
            _friends,
            _chat,
            _conversations,
            _notifications,
            _clipboard,
            _timeProvider);
        return InlineUiContext.CreateViewModel(createViewModel);
    }

    private static FriendshipRejectedException CreateRejection(FriendshipRejection rejection)
    {
        var cause = new InvalidOperationException();
        return new FriendshipRejectedException(rejection, cause);
    }

    private int CountCalls(string methodName)
    {
        return _friends.ReceivedCalls().Count(call => call.GetMethodInfo().Name == methodName);
    }
}
