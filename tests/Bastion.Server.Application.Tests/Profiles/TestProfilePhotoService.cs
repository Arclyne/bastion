using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Moderation;
using Bastion.Domain.Profiles;
using Bastion.Domain.Sessions;
using Bastion.Domain.Tests.Profiles;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Common;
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
    private const string UnknownToken = "unknown-token";
    private const string UnknownNickname = "nadie_aqui";
    private const int SmallSide = 128;
    private const byte ChosenIconId = 19;
    private const int NoSaves = 0;
    private const int OneSave = 1;
    private const int OneFile = 1;
    private const int TwoFiles = 2;
    private const int OneTransaction = 1;

    private static readonly DateTime _now = new(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");

    private static readonly SessionAttempt _attempt = new(
        FakeSessionTokenGenerator.Token,
        _connection,
        _now);

    private static readonly string _previousFileName =
        ProfilePhotoPolicy.CreateFileName(new Guid("0123456789abcdef0123456789abcdef"));

    private static readonly string _otherDeviceFileName =
        ProfilePhotoPolicy.CreateFileName(new Guid("fedcba9876543210fedcba9876543210"));

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly FakeProfilePhotoFolder _photoFolder = new();
    private readonly ProfilePhotoService _photoService;

    private int _transactionCountWhenLocking;

    public TestProfilePhotoService()
    {
        _photoService = new ProfilePhotoService(_unitOfWork, _sessionVerifier, _photoFolder);
    }

    [Fact]
    public void ChangePhoto_ValidPhoto_ShowsThePhoto()
    {
        Account account = AddActiveAccount();

        _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        Assert.True(account.HasPhoto);
    }

    [Fact]
    public void ChangePhoto_ValidPhoto_WritesTheFileTheAccountNames()
    {
        Account account = AddActiveAccount();

        _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        Assert.True(_photoFolder.PhotosByFileName.ContainsKey(account.PhotoFileName ?? string.Empty));
    }

    [Fact]
    public void ChangePhoto_BytesThatAreNotPixels_WritesOnlyThePixels()
    {
        Account account = AddActiveAccount();
        byte[] photo = CreateValidPhoto();
        byte[] expectedFile = ProfilePhotoPolicy.Rebuild(photo).GetValue();
        photo[^1] = byte.MaxValue;

        _photoService.ChangePhoto(_attempt, photo);

        Assert.Equal(expectedFile, _photoFolder.PhotosByFileName[account.PhotoFileName ?? string.Empty]);
    }

    [Fact]
    public void ChangePhoto_ValidPhoto_ReturnsTheIdOfTheSavedFile()
    {
        Account account = AddActiveAccount();

        string photoId = _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        Assert.Equal(account.PhotoId, photoId);
    }

    [Fact]
    public void ChangePhoto_ValidPhoto_KeepsTheIcon()
    {
        Account account = AddActiveAccount();
        account.ChangeIcon(ChosenIconId);

        _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        Assert.Equal(ChosenIconId, account.IconId);
    }

    [Fact]
    public void ChangePhoto_PreviousPhoto_DeletesItsFile()
    {
        AddAccountWithPhoto();

        _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        Assert.False(_photoFolder.PhotosByFileName.ContainsKey(_previousFileName));
    }

    [Fact]
    public void ChangePhoto_AnotherDeviceChangedItFirst_DeletesItsFile()
    {
        AddAccountWithPhoto();
        _photoFolder.Write(_otherDeviceFileName, CreateValidPhoto());
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ShowPhotoFromAnotherDevice;

        _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        Assert.False(_photoFolder.PhotosByFileName.ContainsKey(_otherDeviceFileName));
    }

    [Fact]
    public void RemovePhoto_AnotherDeviceChangedItFirst_DeletesItsFile()
    {
        AddAccountWithPhoto();
        _photoFolder.Write(_otherDeviceFileName, CreateValidPhoto());
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ShowPhotoFromAnotherDevice;

        _photoService.RemovePhoto(FakeSessionTokenGenerator.Token, _now);

        Assert.Empty(_photoFolder.PhotosByFileName);
    }

    [Fact]
    public void ChangePhoto_ValidPhoto_LocksTheAccountInsideTheTransaction()
    {
        AddActiveAccount();
        _unitOfWork.AccountRepository.WhenLocking = RecordTransactionCount;

        _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        Assert.Equal(OneTransaction, _transactionCountWhenLocking);
    }

    [Fact]
    public void RemovePhoto_WithPhoto_LocksTheAccountInsideTheTransaction()
    {
        AddAccountWithPhoto();
        _unitOfWork.AccountRepository.WhenLocking = RecordTransactionCount;

        _photoService.RemovePhoto(FakeSessionTokenGenerator.Token, _now);

        Assert.Equal(OneTransaction, _transactionCountWhenLocking);
    }

    [Fact]
    public void ChangePhoto_PngOfAnotherSize_RejectsInvalidPhoto()
    {
        AddActiveAccount();
        byte[] smallPhoto = PngSampleFactory.Create(SmallSide, SmallSide);
        Action changePhoto = () => _photoService.ChangePhoto(_attempt, smallPhoto);

        Exception? exception = Record.Exception(changePhoto);

        var rejection = exception as ProfileRejectedException;
        Assert.Equal(ProfileRejection.InvalidPhoto, rejection?.Rejection);
    }

    [Fact]
    public void ChangePhoto_InvalidPhoto_SavesNothing()
    {
        AddActiveAccount();
        byte[] smallPhoto = PngSampleFactory.Create(SmallSide, SmallSide);
        Action changePhoto = () => _photoService.ChangePhoto(_attempt, smallPhoto);

        _ = Record.Exception(changePhoto);

        Assert.Equal(NoSaves, _unitOfWork.SaveCount);
    }

    [Fact]
    public void ChangePhoto_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        var guestAttempt = new SessionAttempt(GuestToken, _connection, _now);

        Action changePhoto = () => _photoService.ChangePhoto(guestAttempt, CreateValidPhoto());

        Assert.Throws<GuestAccountException>(changePhoto);
    }

    [Fact]
    public void ChangePhoto_FolderFails_KeepsThePreviousPhoto()
    {
        Account account = AddAccountWithPhoto();
        _photoFolder.WriteFailure = new ProfilePhotoFolderException();
        Action changePhoto = () => _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        _ = Record.Exception(changePhoto);

        Assert.Equal(_previousFileName, account.PhotoFileName);
    }

    [Fact]
    public void ChangePhoto_FolderFails_ThrowsProfilePhotoFolderException()
    {
        AddActiveAccount();
        _photoFolder.WriteFailure = new ProfilePhotoFolderException();

        Action changePhoto = () => _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        Assert.Throws<ProfilePhotoFolderException>(changePhoto);
    }

    [Fact]
    public void ChangePhoto_FolderFails_SavesNothing()
    {
        AddAccountWithPhoto();
        _photoFolder.WriteFailure = new ProfilePhotoFolderException();
        Action changePhoto = () => _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        _ = Record.Exception(changePhoto);

        Assert.Equal(NoSaves, _unitOfWork.SaveCount);
    }

    [Fact]
    public void ChangePhoto_ValidPhoto_WritesTheFileBeforeSavingTheAccount()
    {
        AddActiveAccount();
        int fileCountWhenSaving = 0;
        _unitOfWork.WhenSaving = () => fileCountWhenSaving = _photoFolder.PhotosByFileName.Count;

        _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        Assert.Equal(OneFile, fileCountWhenSaving);
    }

    [Fact]
    public void ChangePhoto_DatabaseFails_KeepsOnlyThePreviousFile()
    {
        AddAccountWithPhoto();
        _unitOfWork.SaveFailure = new ConcurrentChangeException();
        Action changePhoto = () => _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        _ = Record.Exception(changePhoto);

        Assert.Equal([_previousFileName], _photoFolder.PhotosByFileName.Keys);
    }

    [Fact]
    public void ChangePhoto_TransactionCannotStart_KeepsOnlyThePreviousFile()
    {
        AddAccountWithPhoto();
        _unitOfWork.TransactionFailure = new InvalidOperationException();
        Action changePhoto = () => _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        _ = Record.Exception(changePhoto);

        Assert.Equal([_previousFileName], _photoFolder.PhotosByFileName.Keys);
    }

    [Fact]
    public void ChangePhoto_ConfirmationFails_KeepsBothFiles()
    {
        AddAccountWithPhoto();
        _unitOfWork.ConfirmationFailure = new InvalidOperationException();
        Action changePhoto = () => _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        _ = Record.Exception(changePhoto);

        Assert.Equal(TwoFiles, _photoFolder.PhotosByFileName.Count);
    }

    [Fact]
    public void ChangePhoto_PreviousFileCannotBeDeleted_StillShowsTheNewPhoto()
    {
        Account account = AddAccountWithPhoto();
        _photoFolder.DeleteFailure = new ProfilePhotoFolderException();

        string photoId = _photoService.ChangePhoto(_attempt, CreateValidPhoto());

        Assert.Equal(photoId, account.PhotoId);
    }

    [Fact]
    public void RemovePhoto_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);

        Action removePhoto = () => _photoService.RemovePhoto(GuestToken, _now);

        Assert.Throws<GuestAccountException>(removePhoto);
    }

    [Fact]
    public void RemovePhoto_WithPhoto_ShowsTheIconAgain()
    {
        Account account = AddAccountWithPhoto();

        _photoService.RemovePhoto(FakeSessionTokenGenerator.Token, _now);

        Assert.False(account.HasPhoto);
    }

    [Fact]
    public void RemovePhoto_WithPhoto_SavesTheAccount()
    {
        AddAccountWithPhoto();

        _photoService.RemovePhoto(FakeSessionTokenGenerator.Token, _now);

        Assert.Equal(OneSave, _unitOfWork.SaveCount);
    }

    [Fact]
    public void RemovePhoto_WithPhoto_DeletesTheFile()
    {
        AddAccountWithPhoto();

        _photoService.RemovePhoto(FakeSessionTokenGenerator.Token, _now);

        Assert.Empty(_photoFolder.PhotosByFileName);
    }

    [Fact]
    public void RemovePhoto_ConfirmationFails_KeepsTheFile()
    {
        AddAccountWithPhoto();
        _unitOfWork.ConfirmationFailure = new InvalidOperationException();
        Action removePhoto = () => _photoService.RemovePhoto(FakeSessionTokenGenerator.Token, _now);

        _ = Record.Exception(removePhoto);

        Assert.Equal([_previousFileName], _photoFolder.PhotosByFileName.Keys);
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
    public void GetPhoto_FileWithBytesThatAreNotPixels_ReturnsOnlyThePixels()
    {
        AddAccountWithPhoto();
        byte[] file = _photoFolder.PhotosByFileName[_previousFileName];
        byte[] expectedPhoto = [.. file];
        file[^1] = byte.MaxValue;

        byte[] photo = _photoService.GetPhoto(FakeSessionTokenGenerator.Token, Nickname, _now);

        Assert.Equal(expectedPhoto, photo);
    }

    [Fact]
    public void GetPhoto_FileThatIsNotAPhoto_RejectsNoPhoto()
    {
        AddAccountWithPhoto();
        _photoFolder.PhotosByFileName[_previousFileName] = PngSampleFactory.Create(SmallSide, SmallSide);

        ProfileRejection? rejection = RecordPhotoRejection(Nickname);

        Assert.Equal(ProfileRejection.NoPhoto, rejection);
    }

    [Fact]
    public void GetPhoto_SuspendedPlayer_RejectsPlayerNotFound()
    {
        Account account = AddAccountWithPhoto();
        var sanction = new Sanction(account.AccountId, SanctionScope.Account, _now.AddDays(1));
        account.ApplySanction(sanction);

        ProfileRejection? rejection = RecordPhotoRejection(Nickname);

        Assert.Equal(ProfileRejection.PlayerNotFound, rejection);
    }

    [Fact]
    public void GetPhoto_UnknownSession_ThrowsInvalidSessionException()
    {
        AddAccountWithPhoto();

        Action getPhoto = () => _photoService.GetPhoto(UnknownToken, Nickname, _now);

        Assert.Throws<InvalidSessionException>(getPhoto);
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

    private void RecordTransactionCount()
    {
        _transactionCountWhenLocking = _unitOfWork.TransactionCount;
    }

    private void ShowPhotoFromAnotherDevice(Account account)
    {
        _photoFolder.Delete(_previousFileName);
        account.ChangePhoto(_otherDeviceFileName);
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
        byte[] savedPhoto = ProfilePhotoPolicy.Rebuild(CreateValidPhoto()).GetValue();
        _photoFolder.PhotosByFileName.Add(_previousFileName, savedPhoto);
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
