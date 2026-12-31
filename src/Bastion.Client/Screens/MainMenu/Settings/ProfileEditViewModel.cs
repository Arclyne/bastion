using System;
using System.Collections.Generic;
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
    private readonly TimeProvider _timeProvider;
    private EditableProfile _savedProfile;
    private int _loadNumber;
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
        _timeProvider = timeProvider;
        Photo = new ProfilePhotoViewModel(session, profiles, photoDrops, photoPreparer);
        _savedProfile = new EditableProfile(ProfilePolicy.FirstIconId, []);
        IEnumerable<IconChoiceViewModel> iconChoices = Enumerable
            .Range(ProfilePolicy.FirstIconId, ProfilePolicy.LastIconId)
            .Select(CreateIconChoice);
        IconChoices = [.. iconChoices];
        IEnumerable<LinkSlotViewModel> linkSlots = Enumerable
            .Range(ProfilePolicy.FirstLinkPosition, ProfilePolicy.MaximumLinkCount)
            .Select(CreateLinkSlot);
        LinkSlots = [.. linkSlots];
        NoticeMessage = string.Empty;
        ShowSelectedIcon(ProfilePolicy.FirstIconId);
    }

    public event EventHandler? ProfileSaved;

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
        Photo.StartListening();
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

        ShowSelectedIcon(iconId);
        Photo.UseIcon();
    }

    public void RemovePhoto()
    {
        if (!IsEditing)
        {
            return;
        }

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
        if (!AreLinksValid())
        {
            return;
        }

        EditableProfile chosenProfile = ReadChosenProfile();
        Stage = ProfileEditStage.Saving;
        try
        {
            string sessionToken = _session.Token;
            EditableProfile savedProfile = await Task.Run(() => _profiles.SaveProfile(sessionToken, chosenProfile));
            _savedProfile = savedProfile;
            await Photo.SaveChanges();
            FinishSave(savedProfile);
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
            ShowNotice(NoticeTone.Error, Strings.ProfileEditOutcomeUnknown);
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
        Photo.StopListening();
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

    private bool AreLinksValid()
    {
        bool areLinksValid = true;
        foreach (LinkSlotViewModel slot in ListShownSlots())
        {
            Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(slot.Text);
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
        IEnumerable<string> chosenLinks = ListShownSlots()
            .Select(slot => slot.Text);
        return new EditableProfile(SelectedIconId, [.. chosenLinks]);
    }

    private bool HasChanges()
    {
        EditableProfile chosenProfile = ReadChosenProfile();
        if (chosenProfile.IconId != _savedProfile.IconId || Photo.HasChanges)
        {
            return true;
        }

        return !chosenProfile.Links.SequenceEqual(_savedProfile.Links);
    }

    private void FinishSave(EditableProfile savedProfile)
    {
        _savedProfile = savedProfile;
        CloseDialog();
        ProfileSaved?.Invoke(this, EventArgs.Empty);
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
                ShowNotice(NoticeTone.Warning, Strings.ProfileEditServerRejectedPhoto);
                break;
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
        Photo.StopListening();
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
