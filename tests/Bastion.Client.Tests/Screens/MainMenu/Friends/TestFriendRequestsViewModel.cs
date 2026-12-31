using System;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Screens.MainMenu.Friends.Requests;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Friends;

public sealed class TestFriendRequestsViewModel
{
    private const string SessionToken = "session-token";
    private const string OwnNickname = "marta_muros";
    private const string PreferredLanguage = "es-MX";
    private const int FirstRow = 0;
    private const int WaitStepMilliseconds = 10;
    private const int MaximumWaitSteps = 500;

    private const string RequesterNickname = "pedro_peon";
    private const string RequesterCode = "PDR7WX";

    private static readonly DateTimeOffset _now = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);

    private readonly IFriendClient _friends = Substitute.For<IFriendClient>();
    private readonly FriendRequestsViewModel _requests;

    public TestFriendRequestsViewModel()
    {
        var session = new LoggedInSession(SessionToken, OwnNickname, PreferredLanguage);
        var timeProvider = new ManualTimeProvider(_now);
        _requests = new FriendRequestsViewModel(session, _friends, timeProvider);
    }

    [Fact]
    public async Task LoadRequests_GuestAccount_ShowsRegisteredAccountsOnly()
    {
        _friends.ListFriendRequests(default!).ThrowsForAnyArgs(CreateRejection(FriendshipRejection.GuestAccount));

        await _requests.LoadRequests();

        Assert.Equal(Strings.RegisteredAccountsOnly, _requests.StatusText);
    }

    [Fact]
    public async Task AcceptToast_ListsReloadedMeanwhile_LeavesNoReceivedRequest()
    {
        _requests.AddReceivedRequest(CreateRequest(), shouldShowToast: true);
        GiveReceivedRequests(CreateRequest());
        await _requests.LoadRequests();

        _ = _requests.AcceptToast();
        await WaitForToastAnswer();

        Assert.False(_requests.HasPending);
    }

    [Fact]
    public async Task Cancel_ListsReloadedMeanwhile_LeavesNoSentRequest()
    {
        GiveSentRequests(CreateRequest());
        await _requests.LoadRequests();
        _requests.ShowSent();
        FriendRequestRowViewModel earlierRow = _requests.VisibleRows[FirstRow];
        await _requests.LoadRequests();

        await _requests.Cancel(earlierRow);

        Assert.Empty(_requests.VisibleRows);
    }

    [Fact]
    public async Task LoadRequests_ToastRequestAnswered_HidesTheToast()
    {
        _requests.AddReceivedRequest(CreateRequest(), shouldShowToast: true);
        GiveReceivedRequests();

        await _requests.LoadRequests();

        Assert.False(_requests.IsToastVisible);
    }

    [Fact]
    public async Task LoadRequests_ToastRequestPending_KeepsTheToast()
    {
        _requests.AddReceivedRequest(CreateRequest(), shouldShowToast: true);
        GiveReceivedRequests(CreateRequest());

        await _requests.LoadRequests();

        Assert.True(_requests.IsToastVisible);
    }

    [Fact]
    public async Task LoadRequests_AcceptingTheToast_KeepsTheToast()
    {
        using var serverAnswer = new ManualResetEventSlim();
        _friends
            .WhenForAnyArgs(friends => friends.AcceptFriendRequest(default!, default!))
            .Do(_ => serverAnswer.Wait());
        _requests.AddReceivedRequest(CreateRequest(), shouldShowToast: true);
        GiveReceivedRequests();
        _ = _requests.AcceptToast();

        await _requests.LoadRequests();
        bool isToastVisible = _requests.IsToastVisible;
        serverAnswer.Set();

        Assert.True(isToastVisible);
    }

    [Fact]
    public async Task LoadRequests_ToastAccepted_KeepsTheToast()
    {
        _requests.AddReceivedRequest(CreateRequest(), shouldShowToast: true);
        GiveReceivedRequests();
        _ = _requests.AcceptToast();
        await WaitForToastAnswer();

        await _requests.LoadRequests();

        Assert.True(_requests.IsToastVisible);
    }

    private static PendingFriendRequest CreateRequest()
    {
        var requester = new PlayerTag(RequesterNickname, RequesterCode);
        return new PendingFriendRequest(requester, _now.UtcDateTime, _now.UtcDateTime.AddDays(1));
    }

    private void GiveReceivedRequests(params PendingFriendRequest[] receivedRequests)
    {
        var listing = new FriendRequestListing(receivedRequests, [], _now.UtcDateTime);
        _friends.ListFriendRequests(default!).ReturnsForAnyArgs(listing);
    }

    private void GiveSentRequests(params PendingFriendRequest[] sentRequests)
    {
        var listing = new FriendRequestListing([], sentRequests, _now.UtcDateTime);
        _friends.ListFriendRequests(default!).ReturnsForAnyArgs(listing);
    }

    private async Task WaitForToastAnswer()
    {
        for (int step = 0; _requests.AreToastActionsVisible && step < MaximumWaitSteps; step++)
        {
            await Task.Delay(WaitStepMilliseconds, TestContext.Current.CancellationToken);
        }
    }

    private static FriendshipRejectedException CreateRejection(FriendshipRejection rejection)
    {
        var cause = new InvalidOperationException();
        return new FriendshipRejectedException(rejection, cause);
    }
}
