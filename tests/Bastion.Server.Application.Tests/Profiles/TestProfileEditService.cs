using System;
using System.Collections.Generic;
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

public sealed class TestProfileEditService
{
    private const string Nickname = "luis_quo";
    private const string Email = "luis.quo@correo.mx";
    private const string FriendCode = "LUQ8T2";
    private const string YouTubeLink = "https://www.youtube.com/@luisquo";
    private const string TwitchLink = "https://www.twitch.tv/luisquo";
    private const string InstagramLink = "https://www.instagram.com/luisquo";
    private const string XLink = "https://x.com/luisquo";
    private const string KickLink = "https://kick.com/luisquo";
    private const string UnlistedLink = "https://luisquo.example.com";
    private const byte ChosenIconId = 19;
    private const byte OtherIconId = 7;
    private const byte UnknownIconId = 40;
    private const byte FirstPosition = 1;
    private const int SecondPosition = 2;
    private const int OneTransaction = 1;
    private const int OneSave = 1;
    private const string PhotoFileName = "0123456789abcdef0123456789abcdef.png";
    private const string PhotoId = "0123456789abcdef0123456789abcdef";

    private static readonly DateTime _now = new(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");

    private static readonly SessionAttempt _attempt = new(
        FakeSessionTokenGenerator.Token,
        _connection,
        _now);

    private static readonly string _otherDeviceFileName =
        ProfilePhotoPolicy.CreateFileName(new Guid("fedcba9876543210fedcba9876543210"));

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly ProfileEditService _profileEditService;

    private IReadOnlyList<string> _linksWhenLocking = [];
    private int _transactionCountWhenLocking;

    public TestProfileEditService()
    {
        _profileEditService = new ProfileEditService(_unitOfWork, _sessionVerifier);
    }

    [Fact]
    public void SaveProfile_PredefinedIcon_ChangesTheIcon()
    {
        Account account = AddActiveAccount();
        var profile = new EditableProfile(ChosenIconId, [TwitchLink]);

        _profileEditService.SaveProfile(_attempt, profile);

        Assert.Equal(ChosenIconId, account.IconId);
    }

    [Fact]
    public void SaveProfile_TwoLinks_SavesThemInTheirOrder()
    {
        Account account = AddActiveAccount();
        string[] chosenLinks = [YouTubeLink, TwitchLink];
        var profile = new EditableProfile(ChosenIconId, chosenLinks);

        _profileEditService.SaveProfile(_attempt, profile);

        IReadOnlyList<string> savedLinks = ListSavedLinks(account);
        Assert.Equal(chosenLinks, savedLinks);
    }

    [Fact]
    public void SaveProfile_PreviousLinks_ReplacesThem()
    {
        Account account = AddActiveAccount();
        var previousLink = new SocialLink(account.AccountId, FirstPosition, InstagramLink);
        _unitOfWork.SocialLinkRepository.Add(previousLink);
        var profile = new EditableProfile(ChosenIconId, [TwitchLink]);

        _profileEditService.SaveProfile(_attempt, profile);

        IReadOnlyList<string> savedLinks = ListSavedLinks(account);
        string[] expectedLinks = [TwitchLink];
        Assert.Equal(expectedLinks, savedLinks);
    }

    [Fact]
    public void SaveProfile_ValidProfile_ReturnsTheSavedLinks()
    {
        AddActiveAccount();
        string[] chosenLinks = [YouTubeLink, TwitchLink];
        var profile = new EditableProfile(ChosenIconId, chosenLinks);

        EditableProfile savedProfile = _profileEditService.SaveProfile(_attempt, profile);

        Assert.Equal(chosenLinks, savedProfile.Links);
    }

    [Fact]
    public void SaveProfile_ValidProfile_SavesInOneTransaction()
    {
        AddActiveAccount();
        var profile = new EditableProfile(ChosenIconId, [TwitchLink]);

        _profileEditService.SaveProfile(_attempt, profile);

        Assert.Equal(OneTransaction, _unitOfWork.TransactionCount);
    }

    [Fact]
    public void SaveProfile_ValidProfile_SavesOnce()
    {
        AddActiveAccount();
        var profile = new EditableProfile(ChosenIconId, [TwitchLink]);

        _profileEditService.SaveProfile(_attempt, profile);

        Assert.Equal(OneSave, _unitOfWork.SaveCount);
    }

    [Fact]
    public void SaveProfile_AccountWithPhoto_ReturnsItsId()
    {
        Account account = AddActiveAccount();
        account.ChangePhoto(PhotoFileName);
        var profile = new EditableProfile(ChosenIconId, [TwitchLink]);

        EditableProfile savedProfile = _profileEditService.SaveProfile(_attempt, profile);

        Assert.Equal(PhotoId, savedProfile.PhotoId);
    }

    [Fact]
    public void SaveProfile_AnotherDeviceSavedFirst_KeepsTheLastIcon()
    {
        Account account = AddActiveAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = changedAccount => changedAccount.ChangeIcon(OtherIconId);
        var profile = new EditableProfile(ChosenIconId, [TwitchLink]);

        _profileEditService.SaveProfile(_attempt, profile);

        Assert.Equal(ChosenIconId, account.IconId);
    }

    [Fact]
    public void SaveProfile_ValidProfile_LocksTheAccountBeforeReplacingTheLinks()
    {
        Account account = AddActiveAccount();
        var previousLink = new SocialLink(account.AccountId, FirstPosition, InstagramLink);
        _unitOfWork.SocialLinkRepository.Add(previousLink);
        _unitOfWork.AccountRepository.ChangeWhileWaiting = RecordSavedLinks;
        var profile = new EditableProfile(ChosenIconId, [TwitchLink]);

        _profileEditService.SaveProfile(_attempt, profile);

        Assert.Equal([InstagramLink], _linksWhenLocking);
    }

    [Fact]
    public void SaveProfile_ValidProfile_LocksTheAccountInsideTheTransaction()
    {
        AddActiveAccount();
        _unitOfWork.AccountRepository.WhenLocking = RecordTransactionCount;
        var profile = new EditableProfile(ChosenIconId, [TwitchLink]);

        _profileEditService.SaveProfile(_attempt, profile);

        Assert.Equal(OneTransaction, _transactionCountWhenLocking);
    }

    [Fact]
    public void SaveProfile_AnotherDeviceChangedThePhoto_ReturnsThatPhoto()
    {
        AddActiveAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ShowOtherDevicePhoto;
        var profile = new EditableProfile(ChosenIconId, [TwitchLink]);

        EditableProfile savedProfile = _profileEditService.SaveProfile(_attempt, profile);

        Assert.Equal(ProfilePhotoPolicy.ToPhotoId(_otherDeviceFileName), savedProfile.PhotoId);
    }

    [Fact]
    public void SaveProfile_AnotherDeviceSavesRightAfter_ReturnsItsOwnLinks()
    {
        AddActiveAccount();
        _unitOfWork.WhenConfirmed = _unitOfWork.SocialLinkRepository.Clear;
        var profile = new EditableProfile(ChosenIconId, [TwitchLink]);

        EditableProfile savedProfile = _profileEditService.SaveProfile(_attempt, profile);

        Assert.Equal([TwitchLink], savedProfile.Links);
    }

    [Fact]
    public void SaveProfile_UnknownIcon_RejectsTheIcon()
    {
        AddActiveAccount();
        var profile = new EditableProfile(UnknownIconId, [TwitchLink]);

        Action saveProfile = () => _profileEditService.SaveProfile(_attempt, profile);

        Exception? exception = Record.Exception(saveProfile);

        var rejection = exception as ProfileRejectedException;
        Assert.Equal(ProfileRejection.UnknownIcon, rejection?.Rejection);
    }

    [Fact]
    public void SaveProfile_FiveLinks_RejectsTooManyLinks()
    {
        AddActiveAccount();
        var profile = new EditableProfile(ChosenIconId, [YouTubeLink, TwitchLink, InstagramLink, XLink, KickLink]);

        Action saveProfile = () => _profileEditService.SaveProfile(_attempt, profile);

        Exception? exception = Record.Exception(saveProfile);

        var rejection = exception as ProfileRejectedException;
        Assert.Equal(ProfileRejection.TooManyLinks, rejection?.Rejection);
    }

    [Fact]
    public void SaveProfile_UnlistedNetworkInSecondPlace_NamesTheSecondLink()
    {
        AddActiveAccount();
        var profile = new EditableProfile(ChosenIconId, [TwitchLink, UnlistedLink]);

        Action saveProfile = () => _profileEditService.SaveProfile(_attempt, profile);

        Exception? exception = Record.Exception(saveProfile);

        var rejection = exception as ProfileRejectedException;
        int[] expectedPositions = [SecondPosition];
        Assert.Equal(expectedPositions, rejection?.RejectedLinkPositions);
    }

    [Fact]
    public void SaveProfile_RejectedLink_KeepsTheIcon()
    {
        Account account = AddActiveAccount();
        var profile = new EditableProfile(ChosenIconId, [UnlistedLink]);

        Action saveProfile = () => _profileEditService.SaveProfile(_attempt, profile);

        _ = Record.Exception(saveProfile);

        Assert.Equal(ProfilePolicy.FirstIconId, account.IconId);
    }

    [Fact]
    public void SaveProfile_GuestAccount_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(FakeSessionTokenGenerator.Token);
        var profile = new EditableProfile(ChosenIconId, [TwitchLink]);

        Action saveProfile = () => _profileEditService.SaveProfile(_attempt, profile);

        Assert.Throws<GuestAccountException>(saveProfile);
    }

    [Fact]
    public void GetEditableProfile_GuestAccount_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(FakeSessionTokenGenerator.Token);

        Action getEditableProfile = () => _profileEditService.GetEditableProfile(FakeSessionTokenGenerator.Token, _now);

        Assert.Throws<GuestAccountException>(getEditableProfile);
    }

    [Fact]
    public void GetEditableProfile_SavedLink_ReturnsIt()
    {
        Account account = AddActiveAccount();
        var savedLink = new SocialLink(account.AccountId, FirstPosition, YouTubeLink);
        _unitOfWork.SocialLinkRepository.Add(savedLink);

        EditableProfile profile = _profileEditService.GetEditableProfile(FakeSessionTokenGenerator.Token, _now);

        string[] expectedLinks = [YouTubeLink];
        Assert.Equal(expectedLinks, profile.Links);
    }

    [Fact]
    public void GetEditableProfile_AccountWithPhoto_ReturnsItsId()
    {
        Account account = AddActiveAccount();
        account.ChangePhoto(PhotoFileName);

        EditableProfile profile = _profileEditService.GetEditableProfile(FakeSessionTokenGenerator.Token, _now);

        Assert.Equal(PhotoId, profile.PhotoId);
    }

    [Fact]
    public void GetEditableProfile_NewAccount_ReturnsTheFirstIcon()
    {
        AddActiveAccount();

        EditableProfile profile = _profileEditService.GetEditableProfile(FakeSessionTokenGenerator.Token, _now);

        Assert.Equal(ProfilePolicy.FirstIconId, profile.IconId);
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

    private static void ShowOtherDevicePhoto(Account account)
    {
        account.ChangePhoto(_otherDeviceFileName);
    }

    private void RecordSavedLinks(Account account)
    {
        _linksWhenLocking = ListSavedLinks(account);
    }

    private void RecordTransactionCount()
    {
        _transactionCountWhenLocking = _unitOfWork.TransactionCount;
    }

    private IReadOnlyList<string> ListSavedLinks(Account account)
    {
        return _unitOfWork.SocialLinkRepository.ListUrlsByAccount(account.AccountId);
    }
}
