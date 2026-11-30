using System;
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

public sealed class TestProfileEditViewModel
{
    private const string SessionToken = "session-token";
    private const string Nickname = "luis_quo";
    private const string PreferredLanguage = "es-MX";
    private const string YouTubeLink = "https://www.youtube.com/@luisquo";
    private const string TwitchLink = "https://www.twitch.tv/luisquo";
    private const string DiscordLink = "https://discord.gg/bastion-luis";
    private const string XLink = "https://x.com/luisquo";
    private const string ShortenedLink = "https://bit.ly/3xYzQ";
    private const byte StoredIconId = 7;
    private const byte ChosenIconId = 19;
    private const int FirstSlot = 0;
    private const int SecondSlot = 1;
    private const int FirstPosition = 1;
    private const int SecondPosition = 2;
    private const int TwoLinks = 2;
    private const int NoCalls = 0;
    private const int OneCall = 1;
    private const string PhotoFilePath = "/Users/luis/Fotos/perfil.jpg";

    private readonly FakeProfileClient _profiles = new FakeProfileClient();
    private readonly FakePhotoDropSource _photoDrops = new FakePhotoDropSource();
    private readonly FakePhotoPreparer _photoPreparer = new FakePhotoPreparer();
    private readonly ProfileEditViewModel _viewModel;

    public TestProfileEditViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        var photoTools = new ProfilePhotoTools(_photoDrops, _photoPreparer);
        _viewModel = new ProfileEditViewModel(session, _profiles, photoTools);
    }

    [Fact]
    public async Task Save_DroppedPhoto_UploadsTheChosenPhoto()
    {
        await _viewModel.Open();
        _photoDrops.DropPhoto(PhotoFilePath);

        await _viewModel.Save();

        Assert.Equal(_photoPreparer.NextPhoto.Png, Assert.Single(_profiles.UploadedPhotos));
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
    public async Task AddLink_FourLinks_KeepsFour()
    {
        _profiles.StoredProfile = new EditableProfile(StoredIconId, [YouTubeLink, TwitchLink, DiscordLink, XLink]);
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
    public async Task Save_Shortener_MarksTheLink()
    {
        await _viewModel.Open();
        _viewModel.AddLink();
        _viewModel.LinkSlots[FirstSlot].Text = ShortenedLink;

        await _viewModel.Save();

        Assert.Equal(Strings.ProfileEditLinkShortener, _viewModel.LinkSlots[FirstSlot].ErrorText);
    }

    [Fact]
    public async Task Save_Shortener_DoesNotCallTheServer()
    {
        await _viewModel.Open();
        _viewModel.AddLink();
        _viewModel.LinkSlots[FirstSlot].Text = ShortenedLink;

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
}
