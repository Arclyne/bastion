using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Profiles;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Profiles;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Accounts;
using Bastion.Server.Application.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Application.Tests.Profiles;

public sealed class TestProfilePhotoService
{
    private const string Nickname = "luis_quo";
    private const string Email = "luis.quo@correo.mx";
    private const string FriendCode = "LUQ8T2";
    private const string GuestToken = "guest-token";
    private const string UnknownNickname = "nadie_aqui";
    private const int SmallSide = 128;
    private const byte ChosenIconId = 19;
    private const int NoSaves = 0;

    private static readonly DateTime _now = new DateTime(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new ClientConnection("10.0.0.7", "device-1", "0.1.0");

    private static readonly SessionAttempt _attempt = new SessionAttempt(
        FakeSessionTokenGenerator.Token,
        _connection,
        _now);

    private static readonly string _previousFileName =
        ProfilePhotoPolicy.CreateFileName(new Guid("0123456789abcdef0123456789abcdef"));

    private readonly FakeUnitOfWork _unitOfWork = new FakeUnitOfWork();
    private readonly FakeSessionVerifier _sessionVerifier = new FakeSessionVerifier();
    private readonly FakeProfilePhotoFolder _photoFolder = new FakeProfilePhotoFolder();
    private readonly ProfilePhotoService _photoService;

    public TestProfilePhotoService()
    {
        _photoService = new ProfilePhotoService(_unitOfWork, _sessionVerifier, _photoFolder);
    }

    [Fact]
    public void UploadPhoto_ValidPhoto_ShowsThePhoto()
    {
        Account account = AddActiveAccount();

        _photoService.UploadPhoto(_attempt, CreateValidPhoto());

        Assert.True(account.HasPhoto);
    }

    [Fact]
    public void UploadPhoto_ValidPhoto_WritesTheFileTheAccountNames()
    {
        Account account = AddActiveAccount();

        _photoService.UploadPhoto(_attempt, CreateValidPhoto());

        Assert.True(_photoFolder.PhotosByFileName.ContainsKey(account.PhotoFileName ?? string.Empty));
    }

    [Fact]
    public void UploadPhoto_ValidPhoto_ReturnsTheIdOfTheSavedFile()
    {
        Account account = AddActiveAccount();

        string photoId = _photoService.UploadPhoto(_attempt, CreateValidPhoto());

        Assert.Equal(ProfilePhotoReader.ReadPhotoId(account), photoId);
    }

    [Fact]
    public void UploadPhoto_ValidPhoto_KeepsTheIcon()
    {
        Account account = AddActiveAccount();
        account.ChangeIcon(ChosenIconId);

        _photoService.UploadPhoto(_attempt, CreateValidPhoto());

        Assert.Equal(ChosenIconId, account.IconId);
    }

    [Fact]
    public void UploadPhoto_PreviousPhoto_DeletesItsFile()
    {
        AddAccountWithPhoto();

        _photoService.UploadPhoto(_attempt, CreateValidPhoto());

        Assert.False(_photoFolder.PhotosByFileName.ContainsKey(_previousFileName));
    }

    [Fact]
    public void UploadPhoto_PngOfAnotherSize_RejectsInvalidPhoto()
    {
        AddActiveAccount();
        byte[] smallPhoto = PngSampleFactory.Create(SmallSide, SmallSide);
        Action upload = () => _photoService.UploadPhoto(_attempt, smallPhoto);

        Exception? exception = Record.Exception(upload);

        var rejection = exception as ProfileRejectedException;
        Assert.Equal(ProfileRejection.InvalidPhoto, rejection?.Rejection);
    }

    [Fact]
    public void UploadPhoto_InvalidPhoto_SavesNothing()
    {
        AddActiveAccount();
        byte[] smallPhoto = PngSampleFactory.Create(SmallSide, SmallSide);
        Action upload = () => _photoService.UploadPhoto(_attempt, smallPhoto);

        Record.Exception(upload);

        Assert.Equal(NoSaves, _unitOfWork.SaveCount);
    }

    [Fact]
    public void UploadPhoto_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        var guestAttempt = new SessionAttempt(GuestToken, _connection, _now);

        Action upload = () => _photoService.UploadPhoto(guestAttempt, CreateValidPhoto());

        Assert.Throws<GuestAccountException>(upload);
    }

    [Fact]
    public void UploadPhoto_FolderFails_KeepsThePreviousPhoto()
    {
        Account account = AddAccountWithPhoto();
        _photoFolder.WriteFailure = new ProfilePhotoFolderException();
        Action upload = () => _photoService.UploadPhoto(_attempt, CreateValidPhoto());

        Record.Exception(upload);

        Assert.Equal(_previousFileName, account.PhotoFileName);
    }

    [Fact]
    public void UploadPhoto_FolderFails_ThrowsProfilePhotoFolderException()
    {
        AddActiveAccount();
        _photoFolder.WriteFailure = new ProfilePhotoFolderException();

        Action upload = () => _photoService.UploadPhoto(_attempt, CreateValidPhoto());

        Assert.Throws<ProfilePhotoFolderException>(upload);
    }

    [Fact]
    public void UploadPhoto_PreviousFileCannotBeDeleted_StillShowsTheNewPhoto()
    {
        Account account = AddAccountWithPhoto();
        _photoFolder.DeleteFailure = new ProfilePhotoFolderException();

        string photoId = _photoService.UploadPhoto(_attempt, CreateValidPhoto());

        Assert.Equal(photoId, ProfilePhotoReader.ReadPhotoId(account));
    }

    [Fact]
    public void RemovePhoto_WithPhoto_ShowsTheIconAgain()
    {
        Account account = AddAccountWithPhoto();

        _photoService.RemovePhoto(FakeSessionTokenGenerator.Token, _now);

        Assert.False(account.HasPhoto);
    }

    [Fact]
    public void RemovePhoto_WithPhoto_DeletesTheFile()
    {
        AddAccountWithPhoto();

        _photoService.RemovePhoto(FakeSessionTokenGenerator.Token, _now);

        Assert.Empty(_photoFolder.PhotosByFileName);
    }

    [Fact]
    public void RemovePhoto_WithoutPhoto_SavesNothing()
    {
        AddActiveAccount();

        _photoService.RemovePhoto(FakeSessionTokenGenerator.Token, _now);

        Assert.Equal(NoSaves, _unitOfWork.SaveCount);
    }

    [Fact]
    public void GetPhoto_PlayerWithPhoto_ReturnsItsBytes()
    {
        AddAccountWithPhoto();

        byte[] photo = _photoService.GetPhoto(FakeSessionTokenGenerator.Token, Nickname, _now);

        Assert.Equal(_photoFolder.PhotosByFileName[_previousFileName], photo);
    }

    [Fact]
    public void GetPhoto_PlayerWithoutPhoto_RejectsNoPhoto()
    {
        AddActiveAccount();

        ProfileRejection? rejection = RecordPhotoRejection(Nickname);

        Assert.Equal(ProfileRejection.NoPhoto, rejection);
    }

    [Fact]
    public void GetPhoto_FileMissingFromTheFolder_RejectsNoPhoto()
    {
        AddAccountWithPhoto();
        _photoFolder.PhotosByFileName.Clear();

        ProfileRejection? rejection = RecordPhotoRejection(Nickname);

        Assert.Equal(ProfileRejection.NoPhoto, rejection);
    }

    [Fact]
    public void GetPhoto_UnknownNickname_RejectsPlayerNotFound()
    {
        AddActiveAccount();

        ProfileRejection? rejection = RecordPhotoRejection(UnknownNickname);

        Assert.Equal(ProfileRejection.PlayerNotFound, rejection);
    }

    private static byte[] CreateValidPhoto()
    {
        return PngSampleFactory.Create(ProfilePhotoPolicy.SidePixels, ProfilePhotoPolicy.SidePixels);
    }

    private ProfileRejection? RecordPhotoRejection(string nickname)
    {
        Action getPhoto = () => _photoService.GetPhoto(FakeSessionTokenGenerator.Token, nickname, _now);
        Exception? exception = Record.Exception(getPhoto);
        var rejection = exception as ProfileRejectedException;
        return rejection?.Rejection;
    }

    private Account AddAccountWithPhoto()
    {
        Account account = AddActiveAccount();
        account.ChangePhoto(_previousFileName);
        _photoFolder.PhotosByFileName.Add(_previousFileName, CreateValidPhoto());
        return account;
    }

    private Account AddActiveAccount()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        account.Activate();
        _unitOfWork.AccountRepository.AddAccount(account);
        var identity = new PlayerIdentity(account.AccountId, Nickname, FriendCode);
        _sessionVerifier.Add(FakeSessionTokenGenerator.Token, identity);
        return account;
    }
}
