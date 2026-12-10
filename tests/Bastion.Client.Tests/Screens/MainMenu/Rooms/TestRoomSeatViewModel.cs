using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Client.Tests.Localization;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

[Collection(nameof(GlobalCultureCollectionDefinition))]
public sealed class TestRoomSeatViewModel : IDisposable
{
    private const string GuestNickname = "Guest#7";
    private const string SpanishGuestName = "Invitado#7";
    private const string SpanishCultureName = "es-MX";
    private const string RegisteredNickname = "luis_quo";
    private const int GuestSeatIndex = 1;
    private const byte GuestIconId = 5;

    private static readonly PlayerAvatar _photoAvatar = new(GuestIconId, "guest-photo");
    private static readonly PlayerAvatar _otherPhotoAvatar = new(GuestIconId, "other-photo");
    private static readonly byte[] _photo = [1, 2, 3];

    private readonly CultureInfo _originalUiCulture = CultureInfo.CurrentUICulture;
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private readonly RoomSeatViewModel _seat = new(GuestSeatIndex);

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _originalUiCulture;
        CultureInfo.CurrentCulture = _originalCulture;
    }

    [Fact]
    public void ShowMember_GuestInSpanish_WritesInvitado()
    {
        UseCulture(SpanishCultureName);
        PrivateRoomMember member = CreateMember(GuestNickname);

        _seat.ShowMember(member, PrivateRoomSampleFactory.HostNickname, isHostView: true);

        Assert.Equal(SpanishGuestName, _seat.NameText);
    }

    [Fact]
    public void ShowMember_OwnGuestSeatInSpanish_WritesInvitadoAsYou()
    {
        UseCulture(SpanishCultureName);
        PrivateRoomMember member = CreateMember(GuestNickname);
        string expectedName = string.Format(CultureInfo.CurrentCulture, Strings.RoomOwnNameFormat, SpanishGuestName);

        _seat.ShowMember(member, GuestNickname, isHostView: false);

        Assert.Equal(expectedName, _seat.NameText);
    }

    [Fact]
    public void ShowMember_GuestInSpanish_KeepsStoredNickname()
    {
        UseCulture(SpanishCultureName);
        PrivateRoomMember member = CreateMember(GuestNickname);

        _seat.ShowMember(member, PrivateRoomSampleFactory.HostNickname, isHostView: true);

        Assert.Equal(GuestNickname, _seat.Nickname);
    }

    [Fact]
    public void ShowMember_RegisteredPlayerInSpanish_KeepsNickname()
    {
        UseCulture(SpanishCultureName);
        PrivateRoomMember member = CreateMember(RegisteredNickname);

        _seat.ShowMember(member, PrivateRoomSampleFactory.HostNickname, isHostView: true);

        Assert.Equal(RegisteredNickname, _seat.NameText);
    }

    [Fact]
    public void ShowMember_OtherPlayer_IsReportable()
    {
        PrivateRoomMember member = CreateMember(RegisteredNickname);

        _seat.ShowMember(member, PrivateRoomSampleFactory.HostNickname, isHostView: false);

        Assert.True(_seat.IsReportable);
    }

    [Fact]
    public void ShowMember_OwnSeat_IsNotReportable()
    {
        PrivateRoomMember member = CreateMember(RegisteredNickname);

        _seat.ShowMember(member, RegisteredNickname, isHostView: false);

        Assert.False(_seat.IsReportable);
    }

    [Fact]
    public void ShowMember_MemberWithIcon_ShowsSameIcon()
    {
        PrivateRoomMember member = CreateMember(RegisteredNickname) with { Avatar = _photoAvatar };

        _seat.ShowMember(member, PrivateRoomSampleFactory.HostNickname, isHostView: true);

        Assert.Equal(GuestIconId, _seat.IconId);
    }

    [Fact]
    public void ShowPhoto_SeatAvatar_ShowsPhoto()
    {
        PrivateRoomMember member = CreateMember(RegisteredNickname) with { Avatar = _photoAvatar };
        _seat.ShowMember(member, PrivateRoomSampleFactory.HostNickname, isHostView: true);

        _seat.ShowPhoto(_photoAvatar, _photo);

        Assert.Equal(_photo, _seat.PhotoBytes);
    }

    [Fact]
    public void ShowPhoto_AvatarNoLongerInSeat_KeepsSeatWithoutPhoto()
    {
        PrivateRoomMember member = CreateMember(RegisteredNickname) with { Avatar = _otherPhotoAvatar };
        _seat.ShowMember(member, PrivateRoomSampleFactory.HostNickname, isHostView: true);

        _seat.ShowPhoto(_photoAvatar, _photo);

        Assert.Empty(_seat.PhotoBytes);
    }

    [Fact]
    public void ShowFree_SeatWithPhoto_ClearsPhoto()
    {
        PrivateRoomMember member = CreateMember(RegisteredNickname) with { Avatar = _photoAvatar };
        _seat.ShowMember(member, PrivateRoomSampleFactory.HostNickname, isHostView: true);
        _seat.ShowPhoto(_photoAvatar, _photo);

        _seat.ShowFree();

        Assert.Empty(_seat.PhotoBytes);
    }

    private static PrivateRoomMember CreateMember(string nickname)
    {
        return new PrivateRoomMember
        {
            Nickname = nickname,
            SeatIndex = GuestSeatIndex,
            IsReady = false,
            IsHost = false,
        };
    }

    private static void UseCulture(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
    }
}
