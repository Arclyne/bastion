using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Screens;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Settings;

public sealed class TestProfilePhotoViewModel
{
    private const string SessionToken = "session-token";
    private const string Nickname = "luis_quo";
    private const string PreferredLanguage = "es-MX";
    private const string PhotoFilePath = "/Users/luis/Fotos/perfil.jpg";
    private const long BytesPerMegabyte = 1024 * 1024;
    private const int OneCall = 1;

    private static readonly byte[] _savedPhoto = [0x89, 0x50, 0x4E, 0x47, 0x01];
    private static readonly byte[] _latestPhoto = [0x89, 0x50, 0x4E, 0x47, 0x03];

    private readonly FakeProfileClient _profiles = new();
    private readonly FakePhotoPreparer _photoPreparer = new();
    private readonly ProfilePhotoViewModel _photo;

    public TestProfilePhotoViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _photo = new ProfilePhotoViewModel(session, _profiles, _photoPreparer);
    }

    [Fact]
    public void UsePhotoFile_ReadyPhoto_ShowsIt()
    {
        _photo.UsePhotoFile(PhotoFilePath);

        Assert.Equal(_photoPreparer.NextPhoto.Png, _photo.PhotoBytes);
    }

    [Fact]
    public void UsePhotoFile_ReadyPhoto_WaitsToChangeIt()
    {
        _photo.UsePhotoFile(PhotoFilePath);

        Assert.Equal(PhotoChange.NewPhoto, _photo.PendingChange);
    }

    [Fact]
    public void UsePhotoFile_UnsupportedFile_AsksForPngOrJpg()
    {
        _photoPreparer.NextPhoto = PreparedPhoto.Rejected(PhotoDefect.UnsupportedFile);

        _photo.UsePhotoFile(PhotoFilePath);

        Assert.Equal(Strings.ProfileEditPhotoUnsupported, _photo.ErrorText);
    }

    [Fact]
    public void UsePhotoFile_TooLarge_NamesTheLimit()
    {
        _photoPreparer.NextPhoto = PreparedPhoto.Rejected(PhotoDefect.TooLarge);
        const long LimitMegabytes = PreparedPhoto.MaximumSourceByteCount / BytesPerMegabyte;

        _photo.UsePhotoFile(PhotoFilePath);

        string limitText = LimitMegabytes.ToString(CultureInfo.CurrentCulture);
        Assert.Contains(limitText, _photo.ErrorText, StringComparison.Ordinal);
    }

    [Fact]
    public void UsePhotoFile_TooManyPixels_AsksForASmallerOne()
    {
        _photoPreparer.NextPhoto = PreparedPhoto.Rejected(PhotoDefect.TooManyPixels);

        _photo.UsePhotoFile(PhotoFilePath);

        Assert.Equal(Strings.ProfileEditPhotoTooManyPixels, _photo.ErrorText);
    }

    [Fact]
    public void UsePhotoFile_ReadyAfterARejectedOne_ClearsTheError()
    {
        PreparedPhoto readyPhoto = _photoPreparer.NextPhoto;
        _photoPreparer.NextPhoto = PreparedPhoto.Rejected(PhotoDefect.UnsupportedFile);
        _photo.UsePhotoFile(PhotoFilePath);
        _photoPreparer.NextPhoto = readyPhoto;

        _photo.UsePhotoFile(PhotoFilePath);

        Assert.Empty(_photo.ErrorText);
    }

    [Fact]
    public void UseIcon_AfterARejectedFile_ClearsTheError()
    {
        _photoPreparer.NextPhoto = PreparedPhoto.Rejected(PhotoDefect.UnsupportedFile);
        _photo.UsePhotoFile(PhotoFilePath);

        _photo.UseIcon();

        Assert.Empty(_photo.ErrorText);
    }

    [Fact]
    public void UsePhotoFile_Unreadable_KeepsTheShownAvatar()
    {
        _photoPreparer.NextPhoto = PreparedPhoto.Rejected(PhotoDefect.Unreadable);

        _photo.UsePhotoFile(PhotoFilePath);

        Assert.False(_photo.HasPhoto);
    }

    [Fact]
    public async Task ShowSavedPhoto_PhotoId_ShowsTheStoredPhoto()
    {
        _profiles.StoredPhoto = _savedPhoto;

        await _photo.ShowSavedPhoto(FakeProfileClient.DefaultPhotoId);

        Assert.Equal(_savedPhoto, _photo.PhotoBytes);
    }

    [Fact]
    public async Task ShowSavedPhoto_EarlierReadEndsLast_KeepsTheLatestPhoto()
    {
        Task earlierRead = await StartHeldRead();
        _profiles.IsPhotoHeld = false;
        _profiles.StoredPhoto = _latestPhoto;
        await _photo.ShowSavedPhoto(FakeProfileClient.DefaultPhotoId);

        _profiles.HeldCallRelease.Release();
        await earlierRead;

        Assert.Equal(_latestPhoto, _photo.PhotoBytes);
    }

    [Fact]
    public async Task ShowSavedPhoto_EarlierReadFailsLast_ShowsNoError()
    {
        Task earlierRead = await StartHeldRead();
        _profiles.IsPhotoHeld = false;
        await _photo.ShowSavedPhoto(FakeProfileClient.DefaultPhotoId);
        _profiles.PhotoFailure = new ServerErrorException();

        _profiles.HeldCallRelease.Release();
        await earlierRead;

        Assert.False(_photo.HasError);
    }

    [Fact]
    public async Task ShowSavedPhoto_ServerUnreachable_ShowsTheIcon()
    {
        _profiles.PhotoFailure = new ServerUnreachableException(new InvalidOperationException());

        await _photo.ShowSavedPhoto(FakeProfileClient.DefaultPhotoId);

        Assert.False(_photo.HasPhoto);
    }

    [Fact]
    public async Task ShowSavedPhoto_SecondReadFails_DoesNotShowTheEarlierOne()
    {
        await ShowSavedPhoto();
        _profiles.PhotoFailure = new ServerErrorException();

        await _photo.ShowSavedPhoto(FakeProfileClient.DefaultPhotoId);

        Assert.False(_photo.HasPhoto);
    }

    [Fact]
    public async Task ShowSavedPhoto_ServerUnreachable_SaysThePhotoIsNotShown()
    {
        _profiles.PhotoFailure = new ServerUnreachableException(new InvalidOperationException());

        await _photo.ShowSavedPhoto(FakeProfileClient.DefaultPhotoId);

        Assert.Equal(Strings.ProfileEditPhotoNotShown, _photo.ErrorText);
    }

    [Fact]
    public async Task ShowSavedPhoto_ServerUnreachable_LetsThePlayerRemoveIt()
    {
        _profiles.PhotoFailure = new ServerUnreachableException(new InvalidOperationException());

        await _photo.ShowSavedPhoto(FakeProfileClient.DefaultPhotoId);

        Assert.True(_photo.CanRemove);
    }

    [Fact]
    public async Task ShowSavedPhoto_NoPhotoId_HasNothingToRemove()
    {
        await _photo.ShowSavedPhoto(string.Empty);

        Assert.False(_photo.CanRemove);
    }

    [Fact]
    public async Task UseIcon_UnreadablePhoto_WaitsToRemoveIt()
    {
        _profiles.PhotoFailure = new ServerErrorException();
        await _photo.ShowSavedPhoto(FakeProfileClient.DefaultPhotoId);

        _photo.UseIcon();

        Assert.Equal(PhotoChange.Removal, _photo.PendingChange);
    }

    [Fact]
    public async Task UseIcon_SavedPhoto_HasNothingElseToRemove()
    {
        await ShowSavedPhoto();

        _photo.UseIcon();

        Assert.False(_photo.CanRemove);
    }

    [Fact]
    public async Task UseIcon_AfterSavingAPhoto_WaitsToRemoveIt()
    {
        _photo.UsePhotoFile(PhotoFilePath);
        await _photo.SaveChanges();

        _photo.UseIcon();

        Assert.Equal(PhotoChange.Removal, _photo.PendingChange);
    }

    [Fact]
    public async Task UseIcon_AfterRemovingThePhoto_HasNoChanges()
    {
        await ShowSavedPhoto();
        _photo.UseIcon();
        await _photo.SaveChanges();

        _photo.UseIcon();

        Assert.False(_photo.HasChanges);
    }

    [Fact]
    public async Task UseIcon_SavedPhoto_WaitsToRemoveIt()
    {
        await ShowSavedPhoto();

        _photo.UseIcon();

        Assert.Equal(PhotoChange.Removal, _photo.PendingChange);
    }

    [Fact]
    public void UseIcon_NoSavedPhoto_HasNoChanges()
    {
        _photo.UsePhotoFile(PhotoFilePath);

        _photo.UseIcon();

        Assert.False(_photo.HasChanges);
    }

    [Fact]
    public async Task UseIcon_AfterAnUnconfirmedPhoto_WaitsToRemoveIt()
    {
        _photo.UsePhotoFile(PhotoFilePath);
        _profiles.PhotoFailure = new ConnectionLostException();
        _ = await Record.ExceptionAsync(_photo.SaveChanges);

        _photo.UseIcon();

        Assert.Equal(PhotoChange.Removal, _photo.PendingChange);
    }

    [Fact]
    public async Task SaveChanges_PhotoRemoved_RemovesItOnTheServer()
    {
        await ShowSavedPhoto();
        _photo.UseIcon();

        await _photo.SaveChanges();

        Assert.Equal(OneCall, _profiles.RemovePhotoCount);
    }

    [Fact]
    public async Task SaveChanges_PhotoChosen_HasNoChangesLeft()
    {
        _photo.UsePhotoFile(PhotoFilePath);

        await _photo.SaveChanges();

        Assert.False(_photo.HasChanges);
    }

    [Fact]
    public async Task DiscardChanges_PhotoChosen_ShowsTheSavedPhotoAgain()
    {
        await ShowSavedPhoto();
        _photo.UsePhotoFile(PhotoFilePath);

        _photo.DiscardChanges();

        Assert.Equal(_savedPhoto, _photo.PhotoBytes);
    }

    private async Task<Task> StartHeldRead()
    {
        _profiles.IsPhotoHeld = true;
        Task reading = ShowSavedPhoto();
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);
        return reading;
    }

    private Task ShowSavedPhoto()
    {
        _profiles.StoredPhoto = _savedPhoto;
        return _photo.ShowSavedPhoto(FakeProfileClient.DefaultPhotoId);
    }
}
