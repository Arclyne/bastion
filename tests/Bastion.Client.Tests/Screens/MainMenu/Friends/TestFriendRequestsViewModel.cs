using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Friends;

public sealed class TestFriendRequestsViewModel
{
    private const string SessionToken = "session-token";
    private const string OwnNickname = "marta_muros";
    private const string PreferredLanguage = "es-MX";

    private static readonly DateTimeOffset _now = new DateTimeOffset(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeFriendClient _friends = new FakeFriendClient();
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
        _friends.RequestsFailure = CreateRejection(FriendshipRejection.GuestAccount);

        await _requests.LoadRequests();

        Assert.Equal(Strings.RegisteredAccountsOnly, _requests.StatusText);
    }

    private static FriendshipRejectedException CreateRejection(FriendshipRejection rejection)
    {
        var cause = new InvalidOperationException();
        return new FriendshipRejectedException(rejection, cause);
    }
}
