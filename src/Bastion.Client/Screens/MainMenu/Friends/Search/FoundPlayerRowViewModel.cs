using System;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Friends;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Friends.Search;

public sealed class FoundPlayerRowViewModel : ViewModel
{
    public FoundPlayerRowViewModel(FoundPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);

        Nickname = player.Player.Nickname;
        FriendCode = player.Player.FriendCode;
        Relationship = player.Relationship;
    }

    public string Nickname { get; }

    public string FriendCode { get; }

    private FriendRelationship Relationship
    {
        get => Get<FriendRelationship>();
        set => Set(value);
    }

    public bool IsSending
    {
        get => Get<bool>();
        internal set => Set(value);
    }

    [DependsOn(nameof(Relationship))]
    public string ActionKey => Relationship switch
    {
        FriendRelationship.None => nameof(Strings.FriendsAdd),
        FriendRelationship.RequestReceived => nameof(Strings.FriendsAccept),
        FriendRelationship.RequestSent => nameof(Strings.FriendsRequestSent),
        FriendRelationship.AlreadyFriends => nameof(Strings.FriendsAlreadyFriend),
        FriendRelationship.OwnAccount => nameof(Strings.FriendsItsYou),
        _ => throw new InvalidOperationException("Unsupported friend relationship."),
    };

    [DependsOn(nameof(Relationship))]
    [DependsOn(nameof(IsSending))]
    public bool CanPress => !IsSending && HasPendingAction();

    public void ApplyOutcome(FriendRequestOutcome outcome)
    {
        Relationship = outcome == FriendRequestOutcome.FriendshipStarted
            ? FriendRelationship.AlreadyFriends
            : FriendRelationship.RequestSent;
    }

    public void MarkRequestSent()
    {
        Relationship = FriendRelationship.RequestSent;
    }

    private bool HasPendingAction()
    {
        return Relationship == FriendRelationship.None || Relationship == FriendRelationship.RequestReceived;
    }
}
