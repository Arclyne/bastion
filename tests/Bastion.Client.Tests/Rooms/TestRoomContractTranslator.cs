using System;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Rooms;
using Bastion.Contracts.Notifications.Rooms;
using Bastion.Contracts.Rooms;
using Xunit;

namespace Bastion.Client.Tests.Rooms;

public sealed class TestRoomContractTranslator
{
    private const int RoomVersion = 7;
    private const RoomClosedReason UnknownClosedReason = (RoomClosedReason)99;
    private const byte MemberIconId = 7;
    private const string MemberPhotoId = "member-photo";
    private const byte InviteeIconId = 12;

    [Fact]
    public void ToPrivateRoom_Version_KeepsTheVersion()
    {
        var state = new RoomState { Version = RoomVersion };

        var room = RoomContractTranslator.ToPrivateRoom(state);

        Assert.Equal(RoomVersion, room.Version);
    }

    [Fact]
    public void ToPrivateRoom_MemberWithPhoto_GivesMemberSameAvatar()
    {
        var member = new RoomMemberState { Nickname = "sofia_salto", IconId = MemberIconId, PhotoId = MemberPhotoId };
        var state = new RoomState { Members = [member] };
        var expected = new PlayerAvatar(MemberIconId, MemberPhotoId);

        var room = RoomContractTranslator.ToPrivateRoom(state);

        Assert.Equal(expected, room.Members[0].Avatar);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ToPrivateRoom_Member_KeepsWhetherTheyAreAway(bool isAway)
    {
        var member = new RoomMemberState { Nickname = "sofia_salto", IsAway = isAway };
        var state = new RoomState { Members = [member] };

        var room = RoomContractTranslator.ToPrivateRoom(state);

        Assert.Equal(isAway, room.Members[0].IsAway);
    }

    [Fact]
    public void ToPrivateRoom_InviteeWithoutPhoto_GivesInviteeIconWithoutPhoto()
    {
        var invitee = new RoomInviteeState { Nickname = "pedro_peon", IconId = InviteeIconId };
        var state = new RoomState { Invitees = [invitee] };
        var expected = new PlayerAvatar(InviteeIconId, string.Empty);

        var room = RoomContractTranslator.ToPrivateRoom(state);

        Assert.Equal(expected, room.Invitees[0].Avatar);
    }

    [Fact]
    public void ToOwnRoom_NotInRoom_IsOutsideRoom()
    {
        var result = new OwnRoomResult { IsInRoom = false };

        var ownRoom = RoomContractTranslator.ToOwnRoom(result);

        Assert.False(ownRoom.IsInRoom);
    }

    [Fact]
    public void ToOwnRoom_InRoomWithoutRoom_ThrowsServerErrorException()
    {
        var result = new OwnRoomResult { IsInRoom = true };
        Action translate = () => RoomContractTranslator.ToOwnRoom(result);

        Assert.Throws<ServerErrorException>(translate);
    }

    [Theory]
    [InlineData(RoomClosedReason.HostLeft, RoomCloseReason.HostLeft)]
    [InlineData(RoomClosedReason.Kicked, RoomCloseReason.Kicked)]
    [InlineData(RoomClosedReason.Idle, RoomCloseReason.Idle)]
    public void ToCloseReason_AnyReason_MapsSameReason(RoomClosedReason closedReason, RoomCloseReason expected)
    {
        RoomCloseReason reason = RoomContractTranslator.ToCloseReason(closedReason);

        Assert.Equal(expected, reason);
    }

    [Fact]
    public void ToCloseReason_UnknownReason_ThrowsArgumentOutOfRangeException()
    {
        Action translate = () => RoomContractTranslator.ToCloseReason(UnknownClosedReason);

        Assert.Throws<ArgumentOutOfRangeException>(translate);
    }
}
