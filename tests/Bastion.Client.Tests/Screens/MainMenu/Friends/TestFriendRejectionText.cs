using System;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Screens.MainMenu.Friends;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Friends;

public sealed class TestFriendRejectionText
{
    private const FriendshipRejection UnknownRejection = (FriendshipRejection)99;

    [Fact]
    public void Describe_GuestAccount_ReturnsRegisteredAccountsOnly()
    {
        string text = FriendRejectionText.Describe(FriendshipRejection.GuestAccount);

        Assert.Equal(Strings.RegisteredAccountsOnly, text);
    }

    [Theory]
    [InlineData(FriendshipRejection.PlayerNotFound, nameof(Strings.FriendsRejectedNotFound))]
    [InlineData(FriendshipRejection.OwnAccount, nameof(Strings.FriendsItsYou))]
    [InlineData(FriendshipRejection.AlreadyFriends, nameof(Strings.FriendsAlreadyFriend))]
    [InlineData(FriendshipRejection.RequestAlreadySent, nameof(Strings.FriendsRejectedAlreadySent))]
    [InlineData(FriendshipRejection.FriendLimitReached, nameof(Strings.FriendsRejectedOwnLimit))]
    [InlineData(FriendshipRejection.RecipientFriendLimitReached, nameof(Strings.FriendsRejectedTheirLimit))]
    [InlineData(FriendshipRejection.RequestNotFound, nameof(Strings.FriendsRejectedRequestNotFound))]
    [InlineData(FriendshipRejection.NotFriends, nameof(Strings.FriendsRejectedNotFriends))]
    [InlineData(FriendshipRejection.GuestAccount, nameof(Strings.RegisteredAccountsOnly))]
    public void Describe_KnownRejection_ReturnsItsText(FriendshipRejection rejection, string expectedKey)
    {
        string? expectedText = Strings.ResourceManager.GetString(expectedKey, Strings.Culture);

        string text = FriendRejectionText.Describe(rejection);

        Assert.Equal(expectedText, text);
    }

    [Fact]
    public void Describe_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        Action describe = () => FriendRejectionText.Describe(UnknownRejection);

        Assert.Throws<ArgumentOutOfRangeException>(describe);
    }
}
