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

public sealed class ProfileEditViewModel : ViewModel
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(ProfileEditViewModel));

    private readonly LoggedInSession _session;
    private readonly IProfileClient _profiles;
    private EditableProfile _savedProfile;

    public ProfileEditViewModel(
        LoggedInSession session,
        IProfileClient profiles,
        IPhotoDropSource photoDrops,
        IPhotoPreparer photoPreparer)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(photoDrops);
        ArgumentNullException.ThrowIfNull(photoPreparer);

        _session = session;
        _profiles = profiles;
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
        SelectIcon(ProfilePolicy.FirstIconId);
    }

    public event EventHandler? ProfileSaved;

    public event EventHandler? SessionEnded;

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
    [DependsOn(nameof(IsBusy))]
    public bool CanAddLink => !IsBusy && !IsAtLinkLimit;

    private bool IsBusy
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsBusy))]
    public bool IsIdle => !IsBusy;

    [DependsOn(nameof(IsBusy))]
    public string SaveButtonTextKey
    {
        get
        {
            string textKey = IsBusy
                ? nameof(Strings.ProfileEditSaveButtonBusy)
                : nameof(Strings.ProfileEditSaveButton);
            return textKey;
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

        ClearNotice();
        ShowProfile(_savedProfile);
        Photo.DiscardChanges();
        Photo.StartListening();
        IsOpen = true;
        IsBusy = true;
        try
        {
            string sessionToken = _session.Token;
            EditableProfile profile = await Task.Run(() => _profiles.GetEditableProfile(sessionToken));
            _savedProfile = profile;
            ShowProfile(profile);
            await Photo.ShowSavedPhoto(profile.PhotoId);
        }
        catch (ProfileRejectedException ex)
        {
            _logger.Warn($"The server would not give the profile to edit. Rejection={ex.Rejection}", ex);
            ShowRejection(ex);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The session ended while the profile was loading.", ex);
            EndSession();
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached to load the profile.", ex);
            ShowNotice(NoticeTone.Error, Strings.ProfileEditLoadFailure);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection was lost while the profile was loading.", ex);
            ShowNotice(NoticeTone.Error, Strings.ProfileEditLoadFailure);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not load the profile.", ex);
            ShowNotice(NoticeTone.Error, Strings.ProfileEditLoadFailure);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void SelectIcon(byte iconId)
    {
        if (IsBusy)
        {
            return;
        }

        ShowSelectedIcon(iconId);
        Photo.UseIcon();
    }

    public void RemovePhoto()
    {
        if (IsBusy)
        {
            return;
        }

        Photo.UseIcon();
    }

    public void AddLink()
    {
        if (!CanAddLink)
        {
            return;
        }

        LinkSlots[LinkCount].IsShown = true;
        LinkCount++;
    }

    public void RemoveLink(int position)
    {
        if (IsBusy)
        {
            return;
        }

        IEnumerable<string> remainingLinks = ListShownSlots()
            .Where(slot => slot.Position != position)
            .Select(slot => slot.Text);
        ShowLinks([.. remainingLinks]);
    }

    public async Task Save()
    {
        if (IsBusy || !IsOpen)
        {
            return;
        }

        ClearNotice();
        if (!AreLinksValid())
        {
            return;
        }

        EditableProfile chosenProfile = ReadChosenProfile();
        IsBusy = true;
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
            IsBusy = false;
        }
    }

    public void Cancel()
    {
        if (IsBusy)
        {
            return;
        }

        if (HasChanges())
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
        if (IsBusy)
        {
            return;
        }

        CloseDialog();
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
