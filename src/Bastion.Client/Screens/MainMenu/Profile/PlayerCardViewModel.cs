using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Domain.Profiles;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class PlayerCardViewModel : ViewModel
{
    private const int FirstLinkIndex = 0;
    private const int NoLinks = 0;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(PlayerCardViewModel));

    private readonly LoggedInSession _session;
    private readonly IProfileClient _profiles;
    private readonly ProfileEditViewModel _profileEdit;

    public PlayerCardViewModel(LoggedInSession session, IProfileClient profiles, ProfileEditViewModel profileEdit)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(profileEdit);

        _session = session;
        _profiles = profiles;
        _profileEdit = profileEdit;
        _profileEdit.ProfileSaved += HandleProfileSaved;
        ModeTiles =
        [
            new ModeTileViewModel(RankingGameMode.Classic, nameof(Strings.PlayerCardModeClassic)),
            new ModeTileViewModel(RankingGameMode.FourPlayers, nameof(Strings.PlayerCardModeFourPlayers)),
            new ModeTileViewModel(RankingGameMode.Quick, nameof(Strings.PlayerCardModeQuick)),
        ];
        LinkChips = CreateLinkChips();
        Nickname = session.Nickname;
        NoticeMessage = string.Empty;
        IconId = ProfilePolicy.FirstIconId;
        PhotoBytes = [];
    }

    public event EventHandler? SessionEnded;

    public byte IconId
    {
        get => Get<byte>();
        private set => Set(value);
    }

    public byte[] PhotoBytes
    {
        get => Get<byte[]>();
        private set => Set(value);
    }

    public IReadOnlyList<ModeTileViewModel> ModeTiles { get; }

    public IReadOnlyList<LinkChipViewModel> LinkChips { get; }

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string Nickname
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsGuest
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool HasLinks
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsLoaded
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsLoading
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsLoaded))]
    [DependsOn(nameof(IsLoading))]
    public bool IsWaitingForProfile => IsLoading && !IsLoaded;

    [DependsOn(nameof(IsLoaded))]
    [DependsOn(nameof(IsGuest))]
    public bool CanEditProfile => IsLoaded && !IsGuest;

    [DependsOn(nameof(IsLoaded))]
    [DependsOn(nameof(IsGuest))]
    public bool AreRecordsShown => IsLoaded && !IsGuest;

    [DependsOn(nameof(IsLoaded))]
    [DependsOn(nameof(IsGuest))]
    public bool IsGuestNoteShown => IsLoaded && IsGuest;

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

        IsOpen = true;
        await LoadProfile();
    }

    public void Close()
    {
        IsOpen = false;
    }

    public async Task EditProfile()
    {
        if (!CanEditProfile)
        {
            return;
        }

        await _profileEdit.Open();
    }

    private static List<LinkChipViewModel> CreateLinkChips()
    {
        List<LinkChipViewModel> linkChips = [];
        for (int linkIndex = FirstLinkIndex; linkIndex < ProfilePolicy.MaximumLinkCount; linkIndex++)
        {
            linkChips.Add(new LinkChipViewModel());
        }

        return linkChips;
    }

    private async void HandleProfileSaved(object? sender, EventArgs e)
    {
        if (!IsOpen)
        {
            return;
        }

        try
        {
            await LoadProfile();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The profile card could not be reloaded because the connection is closed.", ex);
        }
    }

    private async Task LoadProfile()
    {
        ClearNotice();
        IsLoading = true;
        try
        {
            string sessionToken = _session.Token;
            string nickname = _session.Nickname;
            PlayerProfile profile = await Task.Run(() => _profiles.GetProfile(sessionToken, nickname));
            ShowProfile(profile);
            await ShowPhoto(profile.Owner);
        }
        catch (ProfileRejectedException ex)
        {
            _logger.Warn($"The server would not give the profile card. Rejection={ex.Rejection}", ex);
            ShowNotice(NoticeTone.Error, Strings.PlayerCardPlayerNotFound);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The session ended while the profile card was loading.", ex);
            IsOpen = false;
            SessionEnded?.Invoke(this, EventArgs.Empty);
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached to load the profile card.", ex);
            ShowNotice(NoticeTone.Error, Strings.PlayerCardLoadFailure);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection was lost while the profile card was loading.", ex);
            ShowNotice(NoticeTone.Error, Strings.PlayerCardLoadFailure);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not load the profile card.", ex);
            ShowNotice(NoticeTone.Error, Strings.PlayerCardLoadFailure);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task ShowPhoto(ProfileOwner owner)
    {
        if (!owner.HasPhoto)
        {
            PhotoBytes = [];
            return;
        }

        try
        {
            string sessionToken = _session.Token;
            PhotoBytes = await Task.Run(() => _profiles.GetPhoto(sessionToken, owner.Nickname));
        }
        catch (ProfileRejectedException ex)
        {
            ShowIconInstead(ex);
        }
        catch (ServerUnreachableException ex)
        {
            ShowIconInstead(ex);
        }
        catch (ConnectionLostException ex)
        {
            ShowIconInstead(ex);
        }
        catch (ServerErrorException ex)
        {
            ShowIconInstead(ex);
        }
    }

    private void ShowIconInstead(Exception cause)
    {
        _logger.Warn("The photo of the profile card could not be read; the icon is shown.", cause);
        PhotoBytes = [];
    }

    private void ShowProfile(PlayerProfile profile)
    {
        Nickname = profile.Owner.Nickname;
        IconId = profile.Owner.IconId;
        IsGuest = profile.Owner.IsGuest;
        foreach (ModeTileViewModel modeTile in ModeTiles)
        {
            ShowModeRecord(modeTile, profile.Showcase.ModeRecords);
        }

        IReadOnlyList<string> links = profile.Showcase.Links;
        for (int linkIndex = FirstLinkIndex; linkIndex < LinkChips.Count; linkIndex++)
        {
            ShowLink(LinkChips[linkIndex], links, linkIndex);
        }

        HasLinks = links.Count > NoLinks;
        IsLoaded = true;
    }

    private static void ShowModeRecord(ModeTileViewModel modeTile, IReadOnlyList<ModeRecord> modeRecords)
    {
        ModeRecord? modeRecord = modeRecords.FirstOrDefault(record => record.GameMode == modeTile.GameMode);
        if (modeRecord is null)
        {
            modeTile.Hide();
            return;
        }

        modeTile.Show(modeRecord);
    }

    private static void ShowLink(LinkChipViewModel linkChip, IReadOnlyList<string> links, int linkIndex)
    {
        if (linkIndex >= links.Count)
        {
            linkChip.Hide();
            return;
        }

        linkChip.Show(links[linkIndex]);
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
