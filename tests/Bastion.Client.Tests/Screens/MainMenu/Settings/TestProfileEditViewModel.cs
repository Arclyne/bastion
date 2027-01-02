using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Settings;

public sealed class TestProfileEditViewModel : IDisposable
{
    private const string SessionToken = "session-token";
    private const string Nickname = "luis_quo";
    private const string PreferredLanguage = "es-MX";
    private const string YouTubeLink = "https://www.youtube.com/@luisquo";
    private const string TwitchLink = "https://www.twitch.tv/luisquo";
    private const string InstagramLink = "https://www.instagram.com/luisquo";
    private const string XLink = "https://x.com/luisquo";
    private const string LinkWithoutScheme = "twitch.tv/luisquo";
    private const string LinkWithoutNetwork = "luisquo";
    private const string CompletedLink = "https://twitch.tv/luisquo";
    private const string UnlistedLink = "https://luisquo.example.com";
    private const byte StoredIconId = 7;
    private const byte ChosenIconId = 19;
    private const byte UnknownIconId = 40;
    private const int FirstSlot = 0;
    private const int SecondSlot = 1;
    private const int FirstPosition = 1;
    private const int SecondPosition = 2;
    private const int NoLinks = 0;
    private const int OneLink = 1;
    private const int TwoLinks = 2;
    private const int NoCalls = 0;
    private const int OneCall = 1;
    private const string PhotoFilePath = "/Users/luis/Fotos/perfil.jpg";

    private static readonly byte[] _otherPng = [0x89, 0x50, 0x4E, 0x47, 0x02];

    private readonly FakeProfileClient _profiles = new();
    private readonly FakePhotoDropSource _photoDrops = new();
    private readonly FakePhotoPreparer _photoPreparer = new();
    private readonly ManualTimeProvider _timeProvider = new(DateTimeOffset.UnixEpoch);
    private readonly ProfileEditViewModel _viewModel;

    public TestProfileEditViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _viewModel = new ProfileEditViewModel(session, _profiles, _photoDrops, _photoPreparer, _timeProvider);
    }

    public static TheoryData<Exception> PhotoFailures =>
    [
        new ServerUnreachableException(new InvalidOperationException()),
        new ConnectionLostException(),
        new ServerErrorException(),
    ];

    public void Dispose()
    {
        _viewModel.Dispose();
    }

    [Fact]
    public async Task Save_DroppedPhoto_ChangesToTheChosenPhoto()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);

        await _viewModel.Save();

        Assert.Equal(_photoPreparer.NextPhoto.Png, Assert.Single(_profiles.ChangedPhotos));
    }

    [Fact]
    public async Task Save_DroppedPhoto_ClosesTheDialog()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);

        await _viewModel.Save();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Save_ServerRejectsThePhoto_ShowsTheWarning()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);
        _profiles.PhotoFailure = new ProfileRejectedException(
            ProfileRejection.InvalidPhoto,
            [],
            new InvalidOperationException());

        await _viewModel.Save();

        Assert.Equal(Strings.ProfileEditServerRejectedPhoto, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Save_ServerRejectsThePhoto_ForgetsIt()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);
        _profiles.PhotoFailure = new ProfileRejectedException(
            ProfileRejection.InvalidPhoto,
            [],
            new InvalidOperationException());

        await _viewModel.Save();

        Assert.False(_viewModel.Photo.HasChanges);
    }

    [Theory]
    [MemberData(nameof(PhotoFailures))]
    public async Task Save_OnlyThePhotoFails_SaysTheRestWasSaved(Exception failure)
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);
        _profiles.PhotoFailure = failure;

        await _viewModel.Save();

        Assert.Equal(Strings.ProfileEditPhotoNotSaved, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Save_OnlyThePhotoFails_KeepsThePhotoToTryAgain()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);
        _profiles.PhotoFailure = new ServerErrorException();

        await _viewModel.Save();

        Assert.Equal(PhotoChange.NewPhoto, _viewModel.Photo.PendingChange);
    }

    [Fact]
    public async Task Save_OnlyThePhotoFails_RaisesProfileChanged()
    {
        int changeCount = 0;
        _viewModel.ProfileChanged += (_, _) => changeCount++;
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);
        _profiles.PhotoFailure = new ServerErrorException();

        await _viewModel.Save();

        Assert.Equal(OneCall, changeCount);
    }

    [Fact]
    public async Task Save_OnlyThePhotoFails_DoesNotRaiseProfileSaved()
    {
        bool isProfileSaved = false;
        _viewModel.ProfileSaved += (_, _) => isProfileSaved = true;
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);
        _profiles.PhotoFailure = new ServerErrorException();

        await _viewModel.Save();

        Assert.False(isProfileSaved);
    }

    [Fact]
    public async Task Save_SessionEndsBeforeThePhoto_RaisesSessionEnded()
    {
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);
        _profiles.PhotoFailure = new InvalidSessionException();

        await _viewModel.Save();

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task Save_ValidProfile_RaisesProfileSaved()
    {
        bool isProfileSaved = false;
        _viewModel.ProfileSaved += (_, _) => isProfileSaved = true;
        await _viewModel.Open();

        await _viewModel.Save();

        Assert.True(isProfileSaved);
    }

    [Fact]
    public async Task Save_ValidProfile_RaisesProfileChanged()
    {
        int changeCount = 0;
        _viewModel.ProfileChanged += (_, _) => changeCount++;
        await _viewModel.Open();

        await _viewModel.Save();

        Assert.Equal(OneCall, changeCount);
    }

    [Fact]
    public async Task Save_ConnectionLost_RaisesProfileChanged()
    {
        int changeCount = 0;
        _viewModel.ProfileChanged += (_, _) => changeCount++;
        _profiles.SaveFailure = new ConnectionLostException();
        await _viewModel.Open();

        await _viewModel.Save();

        Assert.Equal(OneCall, changeCount);
    }

    [Fact]
    public async Task Save_LinkCorrectedAfterARejection_ClearsTheNotice()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink]);
        _profiles.SaveFailure = new ProfileRejectedException(
            ProfileRejection.InvalidLinks,
            [FirstPosition],
            new InvalidOperationException());
        await _viewModel.Open();
        await _viewModel.Save();

        _viewModel.LinkSlots[FirstSlot].Text = TwitchLink;

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task SelectIcon_AfterAFailure_ClearsTheNotice()
    {
        _profiles.SaveFailure = new ServerErrorException();
        await _viewModel.Open();
        await _viewModel.Save();

        _viewModel.SelectIcon(ChosenIconId);

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task RemovePhoto_NotShownAndAfterAFailure_ClearsTheNotice()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [])
        {
            PhotoId = FakeProfileClient.DefaultPhotoId,
        };
        _profiles.PhotoFailure = new ServerErrorException();
        _profiles.SaveFailure = new ServerErrorException();
        await _viewModel.Open();
        await _viewModel.Save();

        _viewModel.RemovePhoto();

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task Save_AnotherPhotoAfterAFailure_ClearsTheNotice()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);
        _profiles.PhotoFailure = new ServerErrorException();
        await _viewModel.Save();
        _photoPreparer.NextPhoto = PreparedPhoto.Ready(_otherPng);

        _photoDrops.DropPhoto(PhotoFilePath);

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task Cancel_DroppedPhoto_AsksToDiscard()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);

        _viewModel.Cancel();

        Assert.True(_viewModel.IsDiscardDialogOpen);
    }

    [Fact]
    public async Task Save_IconChosenOverSavedPhoto_RemovesThePhoto()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [])
        {
            PhotoId = FakeProfileClient.DefaultPhotoId,
        };
        _profiles.StoredPhoto = _photoPreparer.NextPhoto.Png;
        await _viewModel.Open();
        _viewModel.SelectIcon(ChosenIconId);

        await _viewModel.Save();

        Assert.Equal(OneCall, _profiles.RemovePhotoCount);
    }

    [Fact]
    public async Task Open_PhotoDropped_ShowsIt()
    {
        await _viewModel.Open();

        _photoDrops.DropPhoto(PhotoFilePath);

        Assert.Equal(_photoPreparer.NextPhoto.Png, _viewModel.Photo.PhotoBytes);
    }

    [Fact]
    public async Task Open_PhotoDroppedWhileLoading_IgnoresIt()
    {
        Task opening = await StartHeldLoad();

        _photoDrops.DropPhoto(PhotoFilePath);

        bool hasPhoto = _viewModel.Photo.HasPhoto;
        _profiles.HeldCallRelease.Release();
        await opening;
        Assert.False(hasPhoto);
    }

    [Fact]
    public async Task Save_PhotoDroppedWhileSaving_IgnoresIt()
    {
        await _viewModel.Open();
        _profiles.IsSaveHeld = true;
        Task saving = _viewModel.Save();
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);

        _photoDrops.DropPhoto(PhotoFilePath);

        bool hasPhoto = _viewModel.Photo.HasPhoto;
        _profiles.HeldCallRelease.Release();
        await saving;
        Assert.False(hasPhoto);
    }

    [Fact]
    public async Task Cancel_PhotoDroppedWhileAskingToDiscard_IgnoresIt()
    {
        await _viewModel.Open();
        _viewModel.SelectIcon(ChosenIconId);
        _viewModel.Cancel();

        _photoDrops.DropPhoto(PhotoFilePath);

        Assert.False(_viewModel.Photo.HasPhoto);
    }

    [Fact]
    public async Task KeepEditing_PhotoDropped_ShowsIt()
    {
        await _viewModel.Open();
        _viewModel.SelectIcon(ChosenIconId);
        _viewModel.Cancel();
        _viewModel.KeepEditing();

        _photoDrops.DropPhoto(PhotoFilePath);

        Assert.True(_viewModel.Photo.HasPhoto);
    }

    [Fact]
    public async Task Discard_OpenDialog_StopsListeningForPhotos()
    {
        await _viewModel.Open();

        _viewModel.Discard();

        Assert.False(_photoDrops.HasListeners);
    }

    [Fact]
    public async Task Open_StoredProfile_SelectsItsIcon()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink]);

        await _viewModel.Open();

        Assert.Equal(StoredIconId, _viewModel.SelectedIconId);
    }

    [Fact]
    public async Task Open_StoredProfile_ShowsItsLinks()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink, TwitchLink]);

        await _viewModel.Open();

        Assert.Equal(TwoLinks, _viewModel.LinkCount);
    }

    [Fact]
    public async Task Open_LoadFails_ShowsTheLoadFailure()
    {
        _profiles.LoadFailure = new ServerErrorException();

        await _viewModel.Open();

        Assert.Equal(Strings.ProfileEditLoadFailure, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Open_LoadFails_HidesTheForm()
    {
        _profiles.LoadFailure = new ServerErrorException();

        await _viewModel.Open();

        Assert.False(_viewModel.IsFormShown);
    }

    [Fact]
    public async Task Open_LoadFails_OffersToTryAgain()
    {
        _profiles.LoadFailure = new ServerErrorException();

        await _viewModel.Open();

        Assert.Equal((nameof(Strings.CommonRetryButton), true), (_viewModel.ConfirmButtonTextKey, _viewModel.CanConfirm));
    }

    [Fact]
    public async Task Open_GuestAccount_SaysGuestsHaveNoProfile()
    {
        _profiles.LoadFailure = new ProfileRejectedException(
            ProfileRejection.GuestAccount,
            [],
            new InvalidOperationException());

        await _viewModel.Open();

        Assert.Equal(Strings.ProfileEditGuestAccount, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Save_LoadFailed_DoesNotCallTheServer()
    {
        _profiles.LoadFailure = new ServerErrorException();
        await _viewModel.Open();

        await _viewModel.Save();

        Assert.Equal(NoCalls, _profiles.SaveCount);
    }

    [Fact]
    public async Task Confirm_LoadFailed_ShowsTheStoredProfile()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, []);
        _profiles.LoadFailure = new ServerErrorException();
        await _viewModel.Open();
        _profiles.LoadFailure = null;

        await _viewModel.Confirm();

        Assert.Equal((StoredIconId, true), (_viewModel.SelectedIconId, _viewModel.IsEditing));
    }

    [Fact]
    public async Task Confirm_LoadFailed_ClearsTheNotice()
    {
        _profiles.LoadFailure = new ServerErrorException();
        await _viewModel.Open();
        _profiles.LoadFailure = null;

        await _viewModel.Confirm();

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task Confirm_ProfileLoaded_SavesIt()
    {
        await _viewModel.Open();
        _viewModel.SelectIcon(ChosenIconId);

        await _viewModel.Confirm();

        Assert.Equal(ChosenIconId, _profiles.StoredProfile.IconId);
    }

    [Fact]
    public async Task Cancel_LoadFailed_ClosesWithoutAsking()
    {
        _profiles.LoadFailure = new ServerErrorException();
        await _viewModel.Open();

        _viewModel.Cancel();

        Assert.Equal((false, false), (_viewModel.IsOpen, _viewModel.IsDiscardDialogOpen));
    }

    [Fact]
    public async Task Cancel_ProfileLoading_ClosesTheDialog()
    {
        Task opening = await StartHeldLoad();

        _viewModel.Cancel();

        bool isOpen = _viewModel.IsOpen;
        _profiles.HeldCallRelease.Release();
        await opening;
        Assert.False(isOpen);
    }

    [Fact]
    public async Task Cancel_ProfileLoading_IgnoresTheLateProfile()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, []);
        Task opening = await StartHeldLoad();
        _viewModel.Cancel();

        _profiles.HeldCallRelease.Release();
        await opening;

        Assert.Equal((ProfilePolicy.FirstIconId, false), (_viewModel.SelectedIconId, _viewModel.IsEditing));
    }

    [Fact]
    public async Task Cancel_ProfileLoading_IgnoresTheLateSessionEnd()
    {
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;
        _profiles.LateLoadFailure = new InvalidSessionException();
        Task opening = await StartHeldLoad();
        _viewModel.Cancel();

        _profiles.HeldCallRelease.Release();
        await opening;

        Assert.False(hasSessionEnded);
    }

    [Fact]
    public async Task Cancel_ProfileLoading_IgnoresTheLateFailure()
    {
        _profiles.LateLoadFailure = new ServerErrorException();
        Task opening = await StartHeldLoad();
        _viewModel.Cancel();

        _profiles.HeldCallRelease.Release();
        await opening;

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task SelectIcon_ProfileLoading_KeepsTheShownIcon()
    {
        Task opening = await StartHeldLoad();

        _viewModel.SelectIcon(ChosenIconId);

        byte shownIconId = _viewModel.SelectedIconId;
        _profiles.HeldCallRelease.Release();
        await opening;
        Assert.Equal(ProfilePolicy.FirstIconId, shownIconId);
    }

    [Fact]
    public async Task ConfirmButtonTextKey_ProfileLoading_SaysItIsLoading()
    {
        Task opening = await StartHeldLoad();

        string textKey = _viewModel.ConfirmButtonTextKey;

        _profiles.HeldCallRelease.Release();
        await opening;
        Assert.Equal(nameof(Strings.ProfileEditSaveButtonLoading), textKey);
    }

    [Fact]
    public async Task Cancel_ProfileSaving_KeepsTheDialogOpen()
    {
        await _viewModel.Open();
        _profiles.IsSaveHeld = true;
        Task saving = _viewModel.Save();
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);

        _viewModel.Cancel();

        bool isOpen = _viewModel.IsOpen;
        _profiles.HeldCallRelease.Release();
        await saving;
        Assert.True(isOpen);
    }

    [Fact]
    public async Task Dispose_OpenDialog_StopsListeningForPhotos()
    {
        await _viewModel.Open();

        _viewModel.Dispose();

        Assert.False(_photoDrops.HasListeners);
    }

    [Fact]
    public async Task Dispose_SaveThatFailsLater_LeavesTheDialogClosed()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);
        _profiles.PhotoFailure = new ServerErrorException();
        Task saving = await StartHeldSave();

        _viewModel.Dispose();

        _profiles.HeldCallRelease.Release();
        await saving;
        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Dispose_ProfileSaving_StillSavesThePhoto()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);
        Task saving = await StartHeldSave();

        _viewModel.Dispose();

        _profiles.HeldCallRelease.Release();
        await saving;
        Assert.Single(_profiles.ChangedPhotos);
    }

    [Fact]
    public async Task AddLink_FourLinks_KeepsFour()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink, TwitchLink, InstagramLink, XLink]);
        await _viewModel.Open();

        _viewModel.AddLink();

        Assert.Equal(ProfilePolicy.MaximumLinkCount, _viewModel.LinkCount);
    }

    [Fact]
    public async Task RemoveLink_FirstOfTwo_MovesTheSecondUp()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink, TwitchLink]);
        await _viewModel.Open();

        _viewModel.RemoveLink(FirstPosition);

        Assert.Equal(TwitchLink, _viewModel.LinkSlots[FirstSlot].Text);
    }

    [Fact]
    public async Task RemoveLink_LastOfTwo_HidesTheSecondSlot()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink, TwitchLink]);
        await _viewModel.Open();

        _viewModel.RemoveLink(SecondPosition);

        Assert.False(_viewModel.LinkSlots[SecondSlot].IsShown);
    }

    [Fact]
    public async Task RemoveLink_FirstOfTwo_CountsOne()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink, TwitchLink]);
        await _viewModel.Open();

        _viewModel.RemoveLink(FirstPosition);

        Assert.Equal(OneLink, _viewModel.LinkCount);
    }

    [Fact]
    public async Task RemoveLink_AnotherLinkHasAnError_KeepsItsMark()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink]);
        await _viewModel.Open();
        _viewModel.AddLink();
        _viewModel.LinkSlots[SecondSlot].Text = UnlistedLink;
        await _viewModel.Save();
        _timeProvider.Advance(ProfileEditViewModel.PauseBetweenLinkChanges);

        _viewModel.RemoveLink(FirstPosition);

        Assert.Equal(Strings.ProfileEditLinkUnlistedNetwork, _viewModel.LinkSlots[FirstSlot].ErrorText);
    }

    [Fact]
    public async Task RemoveLink_RightAfterAnother_RemovesOnlyTheFirst()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink, TwitchLink]);
        await _viewModel.Open();
        _viewModel.RemoveLink(FirstPosition);

        _viewModel.RemoveLink(FirstPosition);

        Assert.Equal(OneLink, _viewModel.LinkCount);
    }

    [Fact]
    public async Task RemoveLink_AfterThePause_RemovesAnother()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink, TwitchLink, InstagramLink]);
        await _viewModel.Open();
        _viewModel.RemoveLink(FirstPosition);
        _timeProvider.Advance(ProfileEditViewModel.PauseBetweenLinkChanges);

        _viewModel.RemoveLink(FirstPosition);

        Assert.Equal(OneLink, _viewModel.LinkCount);
    }

    [Fact]
    public async Task AddLink_RightAfterAnother_AddsOnlyTheFirst()
    {
        await _viewModel.Open();
        _viewModel.AddLink();

        _viewModel.AddLink();

        Assert.Equal(OneLink, _viewModel.LinkCount);
    }

    [Fact]
    public async Task RemoveLink_SlotNotShown_KeepsTheLinks()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink]);
        await _viewModel.Open();

        _viewModel.RemoveLink(SecondPosition);

        Assert.Equal(OneLink, _viewModel.LinkCount);
    }

    [Fact]
    public async Task LinkSlots_ProfileSaving_AreNotEditable()
    {
        await _viewModel.Open();
        _profiles.IsSaveHeld = true;

        Task saving = _viewModel.Save();
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);
        bool isEditable = _viewModel.LinkSlots[FirstSlot].IsEditable;
        _profiles.HeldCallRelease.Release();
        await saving;

        Assert.False(isEditable);
    }

    [Fact]
    public async Task LinkSlots_ProfileLoaded_AreEditable()
    {
        await _viewModel.Open();

        Assert.True(_viewModel.LinkSlots[FirstSlot].IsEditable);
    }

    [Fact]
    public async Task IsBelowLinkLimit_FourLinks_IsFalse()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink, TwitchLink, InstagramLink, XLink]);

        await _viewModel.Open();

        Assert.False(_viewModel.IsBelowLinkLimit);
    }

    [Fact]
    public async Task Save_LinkWithoutScheme_SavesTheSecureAddress()
    {
        await _viewModel.Open();
        _viewModel.AddLink();
        _viewModel.LinkSlots[FirstSlot].Text = LinkWithoutScheme;

        await _viewModel.Save();

        Assert.Equal([CompletedLink], _profiles.StoredProfile.Links);
    }

    [Fact]
    public async Task Save_LinkWithoutNetwork_KeepsTheTypedText()
    {
        await _viewModel.Open();
        _viewModel.AddLink();
        _viewModel.LinkSlots[FirstSlot].Text = LinkWithoutNetwork;

        await _viewModel.Save();

        Assert.Equal(
            (LinkWithoutNetwork, true),
            (_viewModel.LinkSlots[FirstSlot].Text, _viewModel.LinkSlots[FirstSlot].HasError));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Save_EmptyLinkBetweenOthers_SavesOnlyTheOthers(string emptyText)
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink, InstagramLink, TwitchLink]);
        await _viewModel.Open();
        _viewModel.LinkSlots[SecondSlot].Text = emptyText;

        await _viewModel.Save();

        Assert.Equal([YouTubeLink, TwitchLink], _profiles.StoredProfile.Links);
    }

    [Fact]
    public async Task Save_EmptyLinkBeforeAWrongOne_MarksTheWrongOne()
    {
        await _viewModel.Open();
        _viewModel.AddLink();
        _timeProvider.Advance(ProfileEditViewModel.PauseBetweenLinkChanges);
        _viewModel.AddLink();
        _viewModel.LinkSlots[SecondSlot].Text = UnlistedLink;

        await _viewModel.Save();

        Assert.Equal((UnlistedLink, true), (_viewModel.LinkSlots[FirstSlot].Text, _viewModel.LinkSlots[FirstSlot].HasError));
    }

    [Fact]
    public async Task Cancel_OnlyAnEmptyLink_ClosesWithoutAsking()
    {
        await _viewModel.Open();
        _viewModel.AddLink();

        _viewModel.Cancel();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Save_UnlistedNetwork_MarksTheLink()
    {
        await _viewModel.Open();
        _viewModel.AddLink();
        _viewModel.LinkSlots[FirstSlot].Text = UnlistedLink;

        await _viewModel.Save();

        Assert.Equal(Strings.ProfileEditLinkUnlistedNetwork, _viewModel.LinkSlots[FirstSlot].ErrorText);
    }

    [Fact]
    public async Task Save_UnlistedNetwork_DoesNotCallTheServer()
    {
        await _viewModel.Open();
        _viewModel.AddLink();
        _viewModel.LinkSlots[FirstSlot].Text = UnlistedLink;

        await _viewModel.Save();

        Assert.Equal(NoCalls, _profiles.SaveCount);
    }

    [Fact]
    public async Task Save_ChosenIcon_SavesIt()
    {
        await _viewModel.Open();
        _viewModel.SelectIcon(ChosenIconId);

        await _viewModel.Save();

        Assert.Equal(ChosenIconId, _profiles.StoredProfile.IconId);
    }

    [Fact]
    public async Task Save_ValidProfile_ClosesTheDialog()
    {
        await _viewModel.Open();
        _viewModel.SelectIcon(ChosenIconId);

        await _viewModel.Save();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Save_ServerRejectsTheSecondLink_MarksIt()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink, TwitchLink]);
        _profiles.SaveFailure = new ProfileRejectedException(
            ProfileRejection.InvalidLinks,
            [SecondPosition],
            new InvalidOperationException());
        await _viewModel.Open();

        await _viewModel.Save();

        Assert.Equal(Strings.ProfileEditLinkRejectedByServer, _viewModel.LinkSlots[SecondSlot].ErrorText);
    }

    [Fact]
    public async Task Save_ConnectionLost_SaysTheOutcomeIsUnknown()
    {
        _profiles.SaveFailure = new ConnectionLostException();
        await _viewModel.Open();

        await _viewModel.Save();

        Assert.Equal(Strings.ProfileEditOutcomeUnknown, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Save_SessionEnded_RaisesSessionEnded()
    {
        _profiles.SaveFailure = new InvalidSessionException();
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;
        await _viewModel.Open();

        await _viewModel.Save();

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task Save_AskingToDiscard_DoesNotCallTheServer()
    {
        await _viewModel.Open();
        _viewModel.SelectIcon(ChosenIconId);
        _viewModel.Cancel();

        await _viewModel.Save();

        Assert.Equal(NoCalls, _profiles.SaveCount);
    }

    [Fact]
    public async Task Cancel_ChangedIcon_AsksToDiscard()
    {
        await _viewModel.Open();
        _viewModel.SelectIcon(ChosenIconId);

        _viewModel.Cancel();

        Assert.True(_viewModel.IsDiscardDialogOpen);
    }

    [Fact]
    public async Task Cancel_UnconfirmedIconChangedBack_AsksToDiscard()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, []);
        await _viewModel.Open();
        _viewModel.SelectIcon(ChosenIconId);
        _profiles.SaveFailure = new ConnectionLostException();
        await _viewModel.Save();
        _viewModel.SelectIcon(StoredIconId);

        _viewModel.Cancel();

        Assert.True(_viewModel.IsDiscardDialogOpen);
    }

    [Fact]
    public async Task Cancel_ConfirmedAfterAnUnconfirmedSave_ClosesWithoutAsking()
    {
        await _viewModel.Open();
        _profiles.SaveFailure = new ConnectionLostException();
        await _viewModel.Save();
        _profiles.SaveFailure = null;
        _photoDrops.DropPhoto(PhotoFilePath);
        _profiles.PhotoFailure = new ProfileRejectedException(
            ProfileRejection.InvalidPhoto,
            [],
            new InvalidOperationException());
        await _viewModel.Save();

        _viewModel.Cancel();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Cancel_OpenedAgainAfterAnUnconfirmedSave_ClosesWithoutAsking()
    {
        await _viewModel.Open();
        _profiles.SaveFailure = new ConnectionLostException();
        await _viewModel.Save();
        _viewModel.Cancel();
        _viewModel.Discard();
        await _viewModel.Open();

        _viewModel.Cancel();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Cancel_NoChanges_ClosesTheDialog()
    {
        await _viewModel.Open();

        _viewModel.Cancel();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Discard_AfterAsking_ClosesTheDialog()
    {
        await _viewModel.Open();
        _viewModel.SelectIcon(ChosenIconId);
        _viewModel.Cancel();

        _viewModel.Discard();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Discard_AfterAsking_ClosesTheQuestion()
    {
        await _viewModel.Open();
        _viewModel.SelectIcon(ChosenIconId);
        _viewModel.Cancel();

        _viewModel.Discard();

        Assert.False(_viewModel.IsDiscardDialogOpen);
    }

    [Fact]
    public async Task Discard_DroppedPhoto_ForgetsIt()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);

        _viewModel.Discard();

        Assert.False(_viewModel.Photo.HasChanges);
    }

    [Fact]
    public async Task Cancel_ChangedLink_AsksToDiscard()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink]);
        await _viewModel.Open();
        _viewModel.LinkSlots[FirstSlot].Text = TwitchLink;

        _viewModel.Cancel();

        Assert.True(_viewModel.IsDiscardDialogOpen);
    }

    [Fact]
    public async Task Cancel_OnlyThePhotoWasRejected_ClosesWithoutAsking()
    {
        await _viewModel.Open();
        _viewModel.SelectIcon(ChosenIconId);
        _photoDrops.DropPhoto(PhotoFilePath);
        _profiles.PhotoFailure = new ProfileRejectedException(
            ProfileRejection.InvalidPhoto,
            [],
            new InvalidOperationException());
        await _viewModel.Save();

        _viewModel.Cancel();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Cancel_AfterAFailure_ClearsTheNotice()
    {
        _profiles.SaveFailure = new ServerErrorException();
        await _viewModel.Open();
        await _viewModel.Save();

        _viewModel.Cancel();

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task Cancel_PhotoLoading_LeavesTheProfileClosedToChanges()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [])
        {
            PhotoId = FakeProfileClient.DefaultPhotoId,
        };
        _profiles.IsPhotoHeld = true;
        Task opening = _viewModel.Open();
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);

        _viewModel.Cancel();

        _profiles.HeldCallRelease.Release();
        await opening;
        Assert.False(_viewModel.IsEditing);
    }

    [Fact]
    public async Task Close_ProfileSaving_KeepsTheDialogOpen()
    {
        Task saving = await StartHeldSave();

        _viewModel.Close();

        bool isOpen = _viewModel.IsOpen;
        _profiles.HeldCallRelease.Release();
        await saving;
        Assert.True(isOpen);
    }

    [Fact]
    public async Task Save_DialogClosed_DoesNotCallTheServer()
    {
        await _viewModel.Open();
        _viewModel.Cancel();

        await _viewModel.Save();

        Assert.Equal(NoCalls, _profiles.SaveCount);
    }

    [Fact]
    public async Task Open_AlreadyOpen_LoadsOnce()
    {
        await _viewModel.Open();

        await _viewModel.Open();

        Assert.Equal(OneCall, _profiles.EditableProfileRequestCount);
    }

    [Fact]
    public async Task Open_SessionEnded_RaisesSessionEnded()
    {
        _profiles.LoadFailure = new InvalidSessionException();
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;

        await _viewModel.Open();

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task Open_UnknownIcon_SelectsTheFirstOne()
    {
        _profiles.StoredProfile = new EditableProfile(UnknownIconId, []);

        await _viewModel.Open();

        Assert.Equal(ProfilePolicy.FirstIconId, _viewModel.SelectedIconId);
    }

    [Fact]
    public async Task SelectIcon_AnotherIcon_MarksOnlyThatOne()
    {
        await _viewModel.Open();

        _viewModel.SelectIcon(ChosenIconId);

        IEnumerable<byte> markedIcons = _viewModel.IconChoices
            .Where(iconChoice => iconChoice.IsSelected)
            .Select(iconChoice => iconChoice.IconId);
        Assert.Equal([ChosenIconId], markedIcons);
    }

    [Fact]
    public async Task RemovePhoto_DroppedPhoto_ShowsTheIcon()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);

        _viewModel.RemovePhoto();

        Assert.False(_viewModel.Photo.HasPhoto);
    }

    [Fact]
    public async Task RemovePhoto_ProfileSaving_StillSavesThePhoto()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);
        Task saving = await StartHeldSave();

        _viewModel.RemovePhoto();

        _profiles.HeldCallRelease.Release();
        await saving;
        Assert.Single(_profiles.ChangedPhotos);
    }

    [Fact]
    public async Task AddLink_ProfileSaving_KeepsTheLinks()
    {
        Task saving = await StartHeldSave();

        _viewModel.AddLink();

        int linkCount = _viewModel.LinkCount;
        _profiles.HeldCallRelease.Release();
        await saving;
        Assert.Equal(NoLinks, linkCount);
    }

    [Fact]
    public async Task RemoveLink_ProfileSaving_KeepsTheLink()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink]);
        Task saving = await StartHeldSave();

        _viewModel.RemoveLink(FirstPosition);

        int linkCount = _viewModel.LinkCount;
        _profiles.HeldCallRelease.Release();
        await saving;
        Assert.Equal(OneLink, linkCount);
    }

    [Fact]
    public async Task LinkSlots_MarkedLinkCorrected_ClearsItsMark()
    {
        await _viewModel.Open();
        _viewModel.AddLink();
        _viewModel.LinkSlots[FirstSlot].Text = UnlistedLink;
        await _viewModel.Save();

        _viewModel.LinkSlots[FirstSlot].Text = TwitchLink;

        Assert.False(_viewModel.LinkSlots[FirstSlot].HasError);
    }

    [Fact]
    public async Task Open_UnusableFileDroppedAfterAFailure_KeepsTheNotice()
    {
        _profiles.SaveFailure = new ServerErrorException();
        await _viewModel.Open();
        await _viewModel.Save();
        _photoPreparer.NextPhoto = PreparedPhoto.Rejected(PhotoDefect.UnsupportedFile);

        _photoDrops.DropPhoto(PhotoFilePath);

        Assert.Equal(Strings.ProfileEditServerFailure, _viewModel.NoticeMessage);
    }

    private async Task<Task> StartHeldSave()
    {
        await _viewModel.Open();
        _profiles.IsSaveHeld = true;
        Task saving = _viewModel.Save();
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);
        return saving;
    }

    private async Task<Task> StartHeldLoad()
    {
        _profiles.IsLoadHeld = true;
        Task opening = _viewModel.Open();
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);
        return opening;
    }
}
