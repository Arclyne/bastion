using System.Threading.Tasks;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Profile;

public sealed class TestProfilePhotoCache
{
    private const string SessionToken = "session-token";
    private const string PreferredLanguage = "es-MX";
    private const string Nickname = "marta_muros";
    private const string OtherPhotoId = "fedcba9876543210fedcba9876543210";
    private const int NoRequests = 0;
    private const int OneRequest = 1;
    private const int TwoRequests = 2;

    private static readonly byte[] _photo = [0x89, 0x50, 0x4E, 0x47];
    private static readonly PlayerAvatar _avatarWithPhoto = new(ProfilePolicy.FirstIconId, FakeProfileClient.DefaultPhotoId);
    private static readonly PlayerAvatar _avatarWithoutPhoto = new(ProfilePolicy.FirstIconId, string.Empty);

    private readonly FakeProfileClient _profiles = new();
    private readonly ProfilePhotoCache _cache;

    public TestProfilePhotoCache()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _cache = new ProfilePhotoCache(session, _profiles);
        _profiles.StoredPhoto = _photo;
    }

    [Fact]
    public async Task ReadPhoto_AvatarWithoutPhoto_GivesNoBytesWithoutAsking()
    {
        byte[] photo = await _cache.ReadPhoto(Nickname, _avatarWithoutPhoto);

        Assert.Empty(photo);
        Assert.Equal(NoRequests, _profiles.PhotoRequestCount);
    }

    [Fact]
    public async Task ReadPhoto_AvatarWithPhoto_GivesTheServerPhoto()
    {
        byte[] photo = await _cache.ReadPhoto(Nickname, _avatarWithPhoto);

        Assert.Equal(_photo, photo);
    }

    [Fact]
    public async Task ReadPhoto_SamePhotoTwice_AsksOnce()
    {
        await _cache.ReadPhoto(Nickname, _avatarWithPhoto);

        await _cache.ReadPhoto(Nickname, _avatarWithPhoto);

        Assert.Equal(OneRequest, _profiles.PhotoRequestCount);
    }

    [Fact]
    public async Task ReadPhoto_NewPhotoId_AsksAgain()
    {
        await _cache.ReadPhoto(Nickname, _avatarWithPhoto);
        var avatarWithNewPhoto = new PlayerAvatar(ProfilePolicy.FirstIconId, OtherPhotoId);

        await _cache.ReadPhoto(Nickname, avatarWithNewPhoto);

        Assert.Equal(TwoRequests, _profiles.PhotoRequestCount);
    }

    [Fact]
    public async Task ReadPhoto_ServerFails_GivesNoBytes()
    {
        _profiles.PhotoFailure = new ServerErrorException();

        byte[] photo = await _cache.ReadPhoto(Nickname, _avatarWithPhoto);

        Assert.Empty(photo);
    }

    [Fact]
    public async Task ReadPhoto_AfterFailure_AsksAgain()
    {
        _profiles.PhotoFailure = new ServerErrorException();
        await _cache.ReadPhoto(Nickname, _avatarWithPhoto);
        _profiles.PhotoFailure = null;

        byte[] photo = await _cache.ReadPhoto(Nickname, _avatarWithPhoto);

        Assert.Equal(_photo, photo);
    }
}
