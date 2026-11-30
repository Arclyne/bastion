using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Client.Tests.Fakes;
using Bastion.Client.Tests.Localization;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

[Collection(nameof(GlobalCultureCollectionDefinition))]
public sealed class TestPrivateRoomViewModelCulture : IDisposable
{
    private const string SessionToken = "session-token";
    private const string PreferredLanguage = "es-MX";
    private const string GuestNickname = "Guest#7";
    private const string SpanishGuestName = "Invitado#7";
    private const string SpanishCultureName = "es-MX";

    private static readonly DateTimeOffset _now = new DateTimeOffset(2026, 11, 19, 18, 0, 0, TimeSpan.Zero);

    private readonly CultureInfo _originalUiCulture = CultureInfo.CurrentUICulture;
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private readonly FakeRoomClient _roomClient = new FakeRoomClient();
    private readonly FakeRoomInvitationClient _invitationClient = new FakeRoomInvitationClient();
    private readonly FakeClipboard _clipboard = new FakeClipboard();
    private readonly ManualTimeProvider _timeProvider = new ManualTimeProvider(_now);
    private PrivateRoomViewModel? _viewModel;

    public void Dispose()
    {
        _viewModel?.Dispose();
        CultureInfo.CurrentUICulture = _originalUiCulture;
        CultureInfo.CurrentCulture = _originalCulture;
    }

    [Fact]
    public async Task AskToKick_GuestAccountInSpanish_ShowsInvitadoInTheTitle()
    {
        UseCulture(SpanishCultureName);
        PrivateRoomViewModel host = await OpenRoomAsHost();
        string expectedTitle = string.Format(CultureInfo.CurrentCulture, Strings.RoomKickTitleFormat, SpanishGuestName);

        host.AskToKick(GuestNickname);

        Assert.Equal(expectedTitle, host.KickTitleText);
    }

    [Fact]
    public async Task ConfirmKick_GuestAccountInSpanish_SendsTheStoredNickname()
    {
        UseCulture(SpanishCultureName);
        PrivateRoomViewModel host = await OpenRoomAsHost();
        host.AskToKick(GuestNickname);
        _roomClient.NextRoom = PrivateRoomSampleFactory.CreateHostAlone();
        string[] expectedNicknames = { GuestNickname };

        await host.ConfirmKick();

        Assert.Equal(expectedNicknames, _roomClient.KickedNicknames);
    }

    private static void UseCulture(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
    }

    private async Task<PrivateRoomViewModel> OpenRoomAsHost()
    {
        var session = new LoggedInSession(SessionToken, PrivateRoomSampleFactory.HostNickname, PreferredLanguage);
        var services = new PrivateRoomServices(_roomClient, _clipboard, _timeProvider)
        {
            Invitations = _invitationClient,
        };
        Func<PrivateRoomViewModel> createViewModel = () => new PrivateRoomViewModel(session, services);
        _viewModel = InlineUiContext.CreateViewModel(createViewModel);
        _roomClient.NextRoom = PrivateRoomSampleFactory.CreateWithGuestNickname(GuestNickname);
        _viewModel.OpenCreateSheet();
        await _viewModel.ConfirmSheet();
        return _viewModel;
    }
}
