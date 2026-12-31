using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Sessions;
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
    private const string UnlistedLink = "https://luisquo.example.com";
    private const byte StoredIconId = 7;
    private const byte ChosenIconId = 19;
    private const int FirstSlot = 0;
    private const int SecondSlot = 1;
    private const int FirstPosition = 1;
    private const int SecondPosition = 2;
    private const int OneLink = 1;
    private const int TwoLinks = 2;
    private const int NoCalls = 0;
    private const int OneCall = 1;
    private const string PhotoFilePath = "/Users/luis/Fotos/perfil.jpg";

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

    private async Task<Task> StartHeldLoad()
    {
        _profiles.IsLoadHeld = true;
        Task opening = _viewModel.Open();
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);
        return opening;
    }
}
