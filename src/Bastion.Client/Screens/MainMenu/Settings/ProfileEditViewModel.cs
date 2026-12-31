using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Sessions;
using Bastion.Domain.Common;
using Bastion.Domain.Profiles;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Settings;

public sealed class ProfileEditViewModel : ViewModel, IDisposable
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(ProfileEditViewModel));

    private readonly LoggedInSession _session;
    private readonly IProfileClient _profiles;
    private readonly IPhotoDropSource _photoDrops;
    private readonly TimeProvider _timeProvider;
    private EditableProfile _savedProfile;
    private int _loadNumber;
    private bool _isSaveUnconfirmed;
    private DateTimeOffset _nextLinkChangeTime;

    public ProfileEditViewModel(
        LoggedInSession session,
        IProfileClient profiles,
        IPhotoDropSource photoDrops,
        IPhotoPreparer photoPreparer,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(photoDrops);
        ArgumentNullException.ThrowIfNull(photoPreparer);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _session = session;
        _profiles = profiles;
        _photoDrops = photoDrops;
        _timeProvider = timeProvider;
        Photo = new ProfilePhotoViewModel(session, profiles, photoPreparer);
        _savedProfile = new EditableProfile(ProfilePolicy.FirstIconId, []);
        IEnumerable<IconChoiceViewModel> iconChoices = Enumerable
            .Range(ProfilePolicy.FirstIconId, ProfilePolicy.LastIconId)
            .Select(CreateIconChoice);
        IconChoices = [.. iconChoices];
        IEnumerable<LinkSlotViewModel> linkSlots = Enumerable
            .Range(ProfilePolicy.FirstLinkPosition, ProfilePolicy.MaximumLinkCount)
            .Select(CreateLinkSlot);
        LinkSlots = [.. linkSlots];
        foreach (LinkSlotViewModel slot in LinkSlots)
        {
            slot.PropertyChanged += HandleContentChanged;
        }

        Photo.PropertyChanged += HandleContentChanged;
        NoticeMessage = string.Empty;
        ShowSelectedIcon(ProfilePolicy.FirstIconId);
    }

    public event EventHandler? ProfileSaved;

    public event EventHandler? ProfileChanged;

    public event EventHandler? SessionEnded;

    public static TimeSpan PauseBetweenLinkChanges { get; } = TimeSpan.FromMilliseconds(500);

    public ProfilePhotoViewModel Photo { get; }

    public IReadOnlyList<IconChoiceViewModel> IconChoices { get; }

    public IReadOnlyList<LinkSlotViewModel> LinkSlots { get; }

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsDiscardDialogOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public byte SelectedIconId
    {
        get => Get<byte>();
        private set => Set(value);
    }

    public int LinkCount
    {
        get => Get<int>();
        private set => Set(value);
    }

    [DependsOn(nameof(LinkCount))]
    public string LinkCountText =>
        string.Format(CultureInfo.CurrentCulture, Strings.ProfileEditLinkCountFormat, LinkCount);

    [DependsOn(nameof(LinkCount))]
    public bool IsAtLinkLimit => LinkCount >= ProfilePolicy.MaximumLinkCount;

    [DependsOn(nameof(LinkCount))]
    public bool IsBelowLinkLimit => !IsAtLinkLimit;

    [DependsOn(nameof(LinkCount))]
    [DependsOn(nameof(Stage))]
    public bool CanAddLink => IsEditing && !IsAtLinkLimit;

    private ProfileEditStage Stage
    {
        get => Get<ProfileEditStage>();
        set
        {
            foreach (LinkSlotViewModel slot in LinkSlots)
            {
                slot.IsEditable = value == ProfileEditStage.Editing;
            }

            Set(value);
        }
    }

    [DependsOn(nameof(Stage))]
    public bool IsEditing => Stage == ProfileEditStage.Editing;

    [DependsOn(nameof(Stage))]
    public bool IsFormShown => Stage != ProfileEditStage.LoadFailed;

    [DependsOn(nameof(Stage))]
    public bool CanCancel => Stage != ProfileEditStage.Saving;

    [DependsOn(nameof(Stage))]
    public bool CanConfirm => Stage is ProfileEditStage.Editing or ProfileEditStage.LoadFailed;

    [DependsOn(nameof(Stage))]
    public string ConfirmButtonTextKey
    {
        get
        {
            return Stage switch
            {
                ProfileEditStage.Loading => nameof(Strings.ProfileEditSaveButtonLoading),
                ProfileEditStage.LoadFailed => nameof(Strings.CommonRetryButton),
                ProfileEditStage.Editing => nameof(Strings.ProfileEditSaveButton),
                ProfileEditStage.Saving => nameof(Strings.ProfileEditSaveButtonBusy),
                _ => throw new InvalidOperationException($"Unsupported profile edit stage. Stage={Stage}"),
            };
        }
    }

    public NoticeTone NoticeTone
    {
        get => Get<NoticeTone>();
        private set => Set(value);
    }

    [DependsOn(nameof(NoticeTone))]
    public bool HasNotice => NoticeTone != NoticeTone.None;

    public string NoticeMessage
    {
        get => Get<string>();
        private set => Set(value);
    }

    public async Task Open()
    {
        if (IsOpen)
        {
            return;
        }

        ShowProfile(_savedProfile);
        Photo.DiscardChanges();
        _photoDrops.PhotoDropped += HandlePhotoDropped;
        IsOpen = true;
        await Load();
    }

    public async Task Confirm()
    {
        if (Stage == ProfileEditStage.LoadFailed)
        {
            await Load();
            return;
        }

        await Save();
    }

    public void SelectIcon(byte iconId)
    {
        if (!IsEditing)
        {
            return;
        }

        ClearNotice();
        ShowSelectedIcon(iconId);
        Photo.UseIcon();
    }

    public void RemovePhoto()
    {
        if (!IsEditing)
        {
            return;
        }

        ClearNotice();
        Photo.UseIcon();
    }

    public void AddLink()
    {
        if (!CanAddLink || IsTooSoonToChangeLinks())
        {
            return;
        }

        StartLinkChangePause();
        LinkSlots[LinkCount].IsShown = true;
        LinkCount++;
    }

    public void RemoveLink(int position)
    {
        if (!IsEditing || position > LinkCount || IsTooSoonToChangeLinks())
        {
            return;
        }

        StartLinkChangePause();
        IEnumerable<LinkSlotViewModel> followingSlots = ListShownSlots()
            .Where(slot => slot.Position > position);
        LinkSlotViewModel emptiedSlot = LinkSlots[position - ProfilePolicy.FirstLinkPosition];
        foreach (LinkSlotViewModel followingSlot in followingSlots)
        {
            emptiedSlot.TakeLinkFrom(followingSlot);
            emptiedSlot = followingSlot;
        }

        emptiedSlot.Empty();
        LinkCount--;
    }

    private bool IsTooSoonToChangeLinks()
    {
        return _timeProvider.GetUtcNow() < _nextLinkChangeTime;
    }

    private void StartLinkChangePause()
    {
        _nextLinkChangeTime = _timeProvider.GetUtcNow() + PauseBetweenLinkChanges;
    }

    public async Task Save()
    {
        if (!IsEditing || !IsOpen || IsDiscardDialogOpen)
        {
            return;
        }

        ClearNotice();
        RemoveEmptyLinks();
        if (!AreLinksValid())
        {
            return;
        }

        CompleteLinks();
        EditableProfile chosenProfile = ReadChosenProfile();
        Stage = ProfileEditStage.Saving;
        try
        {
            string sessionToken = _session.Token;
            EditableProfile savedProfile = await Task.Run(() => _profiles.SaveProfile(sessionToken, chosenProfile));
            _savedProfile = savedProfile;
            _isSaveUnconfirmed = false;
            await SavePhoto();
        }
        catch (ProfileRejectedException ex)
        {
            _logger.Warn($"The server turned down the profile. Rejection={ex.Rejection}", ex);
            ShowRejection(ex);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The session ended while the profile was being saved.", ex);
            EndSession();
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection was lost while the profile was being saved.", ex);
            _isSaveUnconfirmed = true;
            ShowNotice(NoticeTone.Error, Strings.ProfileEditOutcomeUnknown);
            ProfileChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached to save the profile.", ex);
            ShowNotice(NoticeTone.Error, Strings.ProfileEditServerFailure);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not save the profile.", ex);
            ShowNotice(NoticeTone.Error, Strings.ProfileEditServerFailure);
        }
        finally
        {
            Stage = ProfileEditStage.Editing;
        }
    }

    public void Cancel()
    {
        if (!CanCancel)
        {
            return;
        }

        if (IsEditing && HasChanges())
        {
            IsDiscardDialogOpen = true;
            return;
        }

        CloseDialog();
    }

    public void KeepEditing()
    {
        IsDiscardDialogOpen = false;
    }

    public void Discard()
    {
        CloseDialog();
    }

    public void Close()
    {
        if (!CanCancel)
        {
            return;
        }

        CloseDialog();
    }

    public void Dispose()
    {
        _loadNumber++;
        _photoDrops.PhotoDropped -= HandlePhotoDropped;
        IsOpen = false;
    }

    private static IconChoiceViewModel CreateIconChoice(int iconNumber)
    {
        byte iconId = (byte)iconNumber;
        return new IconChoiceViewModel(iconId);
    }

    private static LinkSlotViewModel CreateLinkSlot(int position)
    {
        return new LinkSlotViewModel(position);
    }

    private async Task Load()
    {
        _loadNumber++;
        int loadNumber = _loadNumber;
        ClearNotice();
        Stage = ProfileEditStage.Loading;
        try
        {
            string sessionToken = _session.Token;
            EditableProfile profile = await Task.Run(() => _profiles.GetEditableProfile(sessionToken));
            await ShowLoadedProfile(profile, loadNumber);
        }
        catch (ProfileRejectedException ex)
        {
            _logger.Warn($"The server would not give the profile to edit. Rejection={ex.Rejection}", ex);
            FailLoad(DescribeLoadRejection(ex.Rejection), loadNumber);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The session ended while the profile was loading.", ex);
            EndSessionWhileLoading(loadNumber);
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached to load the profile.", ex);
            FailLoad(Strings.ProfileEditLoadFailure, loadNumber);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection was lost while the profile was loading.", ex);
            FailLoad(Strings.ProfileEditLoadFailure, loadNumber);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not load the profile.", ex);
            FailLoad(Strings.ProfileEditLoadFailure, loadNumber);
        }
    }

    private async Task ShowLoadedProfile(EditableProfile profile, int loadNumber)
    {
        if (loadNumber != _loadNumber)
        {
            return;
        }

        _savedProfile = profile;
        _isSaveUnconfirmed = false;
        ShowProfile(profile);
        await Photo.ShowSavedPhoto(profile.PhotoId);
        if (loadNumber == _loadNumber)
        {
            Stage = ProfileEditStage.Editing;
        }
    }

    private void FailLoad(string message, int loadNumber)
    {
        if (loadNumber != _loadNumber)
        {
            return;
        }

        ShowNotice(NoticeTone.Error, message);
        Stage = ProfileEditStage.LoadFailed;
    }

    private void EndSessionWhileLoading(int loadNumber)
    {
        if (loadNumber == _loadNumber)
        {
            EndSession();
        }
    }

    private static string DescribeLoadRejection(ProfileRejection rejection)
    {
        return rejection == ProfileRejection.GuestAccount
            ? Strings.ProfileEditGuestAccount
            : Strings.ProfileEditLoadFailure;
    }

    private IEnumerable<LinkSlotViewModel> ListShownSlots()
    {
        return LinkSlots
            .Where(slot => slot.IsShown);
    }

    private void ShowProfile(EditableProfile profile)
    {
        ShowSelectedIcon(profile.IconId);
        ShowLinks(profile.Links);
    }

    private void ShowSelectedIcon(byte iconId)
    {
        if (!ProfilePolicy.IsPredefinedIcon(iconId))
        {
            return;
        }

        SelectedIconId = iconId;
        foreach (IconChoiceViewModel iconChoice in IconChoices)
        {
            iconChoice.IsSelected = iconChoice.IconId == iconId;
        }
    }

    private void ShowLinks(IReadOnlyList<string> links)
    {
        foreach (LinkSlotViewModel slot in LinkSlots)
        {
            int linkIndex = slot.Position - ProfilePolicy.FirstLinkPosition;
            bool isShown = linkIndex < links.Count;
            slot.IsShown = isShown;
            slot.Text = isShown ? links[linkIndex] : string.Empty;
            slot.ErrorText = string.Empty;
        }

        LinkCount = links.Count;
    }

    private void RemoveEmptyLinks()
    {
        IEnumerable<string> links = ListTypedLinks();
        ShowLinks([.. links]);
    }

    private void CompleteLinks()
    {
        IEnumerable<string> links = ListTypedLinks()
            .Select(ProfilePolicy.CompleteLink);
        ShowLinks([.. links]);
    }

    private bool AreLinksValid()
    {
        bool areLinksValid = true;
        foreach (LinkSlotViewModel slot in ListShownSlots())
        {
            string link = ProfilePolicy.CompleteLink(slot.Text);
            Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(link);
            if (foundDefect.IsFound)
            {
                LinkDefect defect = foundDefect.GetValue();
                slot.ErrorText = DescribeDefect(defect);
                areLinksValid = false;
            }
        }

        return areLinksValid;
    }

    private static string DescribeDefect(LinkDefect defect)
    {
        return defect switch
        {
            LinkDefect.NotWebAddress => Strings.ProfileEditLinkNotWebAddress,
            LinkDefect.UnlistedNetwork => Strings.ProfileEditLinkUnlistedNetwork,
            LinkDefect.NotProfileLink => Strings.ProfileEditLinkNotProfileLink,
            LinkDefect.TooLong => Strings.ProfileEditLinkTooLong,
            _ => throw new ArgumentOutOfRangeException(nameof(defect), defect, "Unsupported link defect."),
        };
    }

    private EditableProfile ReadChosenProfile()
    {
        IEnumerable<string> typedLinks = ListTypedLinks();
        return new EditableProfile(SelectedIconId, [.. typedLinks]);
    }

    private IEnumerable<string> ListTypedLinks()
    {
        IEnumerable<string> typedLinks = ListShownSlots()
            .Select(slot => slot.Text)
            .Where(HasText);
        return typedLinks;
    }

    private static bool HasText(string link)
    {
        return !string.IsNullOrWhiteSpace(link);
    }

    private bool HasChanges()
    {
        EditableProfile chosenProfile = ReadChosenProfile();
        if (_isSaveUnconfirmed || chosenProfile.IconId != _savedProfile.IconId || Photo.HasChanges)
        {
            return true;
        }

        return !chosenProfile.Links.SequenceEqual(_savedProfile.Links);
    }

    private async Task SavePhoto()
    {
        try
        {
            await Photo.SaveChanges();
            FinishSave();
        }
        catch (ProfileRejectedException ex)
        {
            _logger.Warn($"The server turned down the photo. Rejection={ex.Rejection}", ex);
            Photo.DiscardChanges();
            ReportUnsavedPhoto(Strings.ProfileEditServerRejectedPhoto);
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached to save the photo; the rest was saved.", ex);
            ReportUnsavedPhoto(Strings.ProfileEditPhotoNotSaved);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection was lost while the photo was being saved; the rest was saved.", ex);
            ReportUnsavedPhoto(Strings.ProfileEditPhotoNotSaved);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not save the photo; the rest was saved.", ex);
            ReportUnsavedPhoto(Strings.ProfileEditPhotoNotSaved);
        }
    }

    private void ReportUnsavedPhoto(string message)
    {
        ShowNotice(NoticeTone.Warning, message);
        ProfileChanged?.Invoke(this, EventArgs.Empty);
    }

    private void FinishSave()
    {
        CloseDialog();
        ProfileChanged?.Invoke(this, EventArgs.Empty);
        ProfileSaved?.Invoke(this, EventArgs.Empty);
    }

    private void HandlePhotoDropped(object? sender, PhotoDroppedEventArgs e)
    {
        if (!IsEditing || IsDiscardDialogOpen)
        {
            return;
        }

        Photo.UsePhotoFile(e.FilePath);
    }

    private void HandleContentChanged(object? sender, PropertyChangedEventArgs e)
    {
        bool hasNewContent = e.PropertyName is nameof(LinkSlotViewModel.Text)
            or nameof(ProfilePhotoViewModel.PhotoBytes);
        if (hasNewContent && IsEditing)
        {
            ClearNotice();
        }
    }

    private void ShowRejection(ProfileRejectedException rejection)
    {
        switch (rejection.Rejection)
        {
            case ProfileRejection.InvalidLinks:
                MarkRejectedLinks(rejection.RejectedLinkPositions);
                ShowNotice(NoticeTone.Warning, Strings.ProfileEditServerRejectedLinks);
                break;
            case ProfileRejection.TooManyLinks:
                ShowNotice(NoticeTone.Warning, Strings.ProfileEditLinkLimit);
                break;
            case ProfileRejection.UnknownIcon:
                ShowNotice(NoticeTone.Warning, Strings.ProfileEditUnknownIcon);
                break;
            case ProfileRejection.GuestAccount:
                ShowNotice(NoticeTone.Error, Strings.ProfileEditGuestAccount);
                break;
            case ProfileRejection.InvalidPhoto:
            case ProfileRejection.NoPhoto:
            case ProfileRejection.PlayerNotFound:
                ShowNotice(NoticeTone.Error, Strings.ProfileEditServerFailure);
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(rejection),
                    rejection.Rejection,
                    "Unsupported profile rejection.");
        }
    }

    private void MarkRejectedLinks(IReadOnlyList<int> rejectedPositions)
    {
        IEnumerable<LinkSlotViewModel> rejectedSlots = ListShownSlots()
            .Where(slot => rejectedPositions.Contains(slot.Position));
        foreach (LinkSlotViewModel slot in rejectedSlots)
        {
            slot.ErrorText = Strings.ProfileEditLinkRejectedByServer;
        }
    }

    private void EndSession()
    {
        CloseDialog();
        SessionEnded?.Invoke(this, EventArgs.Empty);
    }

    private void CloseDialog()
    {
        _loadNumber++;
        _photoDrops.PhotoDropped -= HandlePhotoDropped;
        Photo.DiscardChanges();
        IsDiscardDialogOpen = false;
        ClearNotice();
        IsOpen = false;
    }

    private void ClearNotice()
    {
        ShowNotice(NoticeTone.None, string.Empty);
    }

    private void ShowNotice(NoticeTone tone, string message)
    {
        NoticeMessage = message;
        NoticeTone = tone;
    }
}
