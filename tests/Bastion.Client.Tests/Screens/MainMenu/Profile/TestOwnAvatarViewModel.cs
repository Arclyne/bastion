using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Profile;

public sealed class TestOwnAvatarViewModel : IDisposable
{
    private const string SessionToken = "session-token";
    private const string PreferredLanguage = "es-MX";
    private const string Nickname = "luis_quo";
    private const byte ChosenIconId = 7;
    private const int NoRequests = 0;

    private static readonly byte[] _photo = [0x89, 0x50, 0x4E, 0x47];

    private readonly FakeProfileClient _profiles = new();
    private readonly ProfileEditViewModel _profileEdit;

    public TestOwnAvatarViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _profileEdit = new ProfileEditViewModel(
            session,
            _profiles,
            new FakePhotoDropSource(),
            new FakePhotoPreparer(),
            TimeProvider.System);
    }

    public void Dispose()
    {
        _profileEdit.Dispose();
    }

    [Fact]
    public async Task Load_RegisteredPlayer_ShowsTheChosenIcon()
    {
        _profiles.StoredProfile = new EditableProfile(ChosenIconId, []);
        OwnAvatarViewModel viewModel = CreateViewModel(isGuest: false);

        await viewModel.Load();

        Assert.Equal(ChosenIconId, viewModel.IconId);
        Assert.Empty(viewModel.PhotoBytes);
    }

    [Fact]
    public async Task Load_PlayerWithPhoto_ShowsThePhoto()
    {
        _profiles.StoredProfile = new EditableProfile(ChosenIconId, []) { PhotoId = FakeProfileClient.DefaultPhotoId };
        _profiles.StoredPhoto = _photo;
        OwnAvatarViewModel viewModel = CreateViewModel(isGuest: false);

        await viewModel.Load();

        Assert.Equal(_photo, viewModel.PhotoBytes);
    }

    [Fact]
    public async Task Load_Guest_DoesNotAskForTheProfile()
    {
        OwnAvatarViewModel viewModel = CreateViewModel(isGuest: true);

        await viewModel.Load();

        Assert.Equal(NoRequests, _profiles.EditableProfileRequestCount);
        Assert.Equal(ProfilePolicy.FirstIconId, viewModel.IconId);
    }

    [Fact]
    public async Task Load_ServerFails_KeepsTheFirstIcon()
    {
        _profiles.LoadFailure = new ServerErrorException();
        OwnAvatarViewModel viewModel = CreateViewModel(isGuest: false);

        await viewModel.Load();

        Assert.Equal(ProfilePolicy.FirstIconId, viewModel.IconId);
        Assert.Empty(viewModel.PhotoBytes);
    }

    private OwnAvatarViewModel CreateViewModel(bool isGuest)
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage)
        {
            IsGuest = isGuest,
        };
        var photos = new ProfilePhotoCache(session, _profiles);
        return new OwnAvatarViewModel(session, _profiles, photos, _profileEdit);
    }
}
