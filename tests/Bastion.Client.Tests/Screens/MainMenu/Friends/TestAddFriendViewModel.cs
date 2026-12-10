using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Screens.MainMenu.Friends.Search;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Friends;

public sealed class TestAddFriendViewModel
{
    private const string SessionToken = "session-token";
    private const string OwnNickname = "marta_muros";
    private const string PreferredLanguage = "es-MX";

    private readonly IFriendClient _friends = Substitute.For<IFriendClient>();
    private readonly AddFriendViewModel _addFriend;

    public TestAddFriendViewModel()
    {
        var session = new LoggedInSession(SessionToken, OwnNickname, PreferredLanguage);
        _addFriend = new AddFriendViewModel(session, _friends);
    }

    [Fact]
    public async Task SearchPlayers_GuestAccount_ShowsRegisteredAccountsOnly()
    {
        _friends.SearchPlayers(default!, default!).ThrowsForAnyArgs(CreateRejection(FriendshipRejection.GuestAccount));

        await _addFriend.SearchPlayers();

        Assert.Equal(Strings.RegisteredAccountsOnly, _addFriend.StatusText);
    }

    private static FriendshipRejectedException CreateRejection(FriendshipRejection rejection)
    {
        var cause = new InvalidOperationException();
        return new FriendshipRejectedException(rejection, cause);
    }
}
