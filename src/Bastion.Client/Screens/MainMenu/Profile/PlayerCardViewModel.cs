using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Friends.Roster;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Domain.Profiles;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class PlayerCardViewModel : ViewModel
{
    private const int FirstLinkIndex = 0;
    private const int NoLinks = 0;
    private const int FirstRowIndex = 0;
    private const int NoSharedMatches = 0;
    private const int ShortNicknameLength = 20;
    private const int SharedMatchRowCount = ProfilePolicy.RecentSharedMatchCount;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(PlayerCardViewModel));

    private readonly LoggedInSession _session;
    private readonly IProfileClient _profiles;
    private readonly ProfileEditViewModel _profileEdit;
    private string _shownNickname;
    private int _loadNumber;

    public PlayerCardViewModel(
        LoggedInSession session,
        IProfileClient profiles,
        ProfileEditViewModel profileEdit,
        PlayerCardActionsViewModel actions,
        OpenLinkDialogViewModel linkDialog)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(profileEdit);
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(linkDialog);

        _session = session;
        _profiles = profiles;
        _profileEdit = profileEdit;
        _profileEdit.ProfileChanged += HandleProfileOutdated;
        _profileEdit.ProfileSaved += HandleProfileSaved;
        _shownNickname = session.Nickname;
        Actions = actions;
        Actions.SessionEnded += HandleActionsSessionEnded;
        Actions.ChallengeRequested += HandleChallengeRequested;
        Actions.RelationshipOutdated += HandleProfileOutdated;
        LinkDialog = linkDialog;
        SharedMatchRows = CreateSharedMatchRows();
        ScoreText = string.Empty;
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

    [DependsOn(nameof(Nickname))]
    public bool IsNicknameLong => Nickname.Length > ShortNicknameLength;

    [DependsOn(nameof(IsNicknameLong))]
    public bool IsNicknameShort => !IsNicknameLong;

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

    public IReadOnlyList<SharedMatchRowViewModel> SharedMatchRows { get; }

    public PlayerCardActionsViewModel Actions { get; }

    public OpenLinkDialogViewModel LinkDialog { get; }

    public bool IsOwnCard
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string ScoreText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool HasSharedMatches
    {
        get => Get<bool>();
        private set => Set(value);
    }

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

    public bool CanRetry
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsLoaded))]
    [DependsOn(nameof(HasLinks))]
    public bool AreLinksShown => IsLoaded && HasLinks;

    [DependsOn(nameof(IsLoaded))]
    [DependsOn(nameof(IsLoading))]
    public bool IsWaitingForProfile => IsLoading && !IsLoaded;

    [DependsOn(nameof(IsLoaded))]
    [DependsOn(nameof(IsGuest))]
    [DependsOn(nameof(IsOwnCard))]
    public bool CanEditProfile => IsLoaded && IsOwnCard && !IsGuest;

    [DependsOn(nameof(IsLoaded))]
    [DependsOn(nameof(IsOwnCard))]
    public bool IsHistoryShown => IsLoaded && IsOwnCard;

    [DependsOn(nameof(IsLoaded))]
    [DependsOn(nameof(IsGuest))]
    [DependsOn(nameof(IsOwnCard))]
    public bool IsOwnNoteShown => IsLoaded && IsOwnCard && !IsGuest;

    [DependsOn(nameof(IsLoaded))]
    [DependsOn(nameof(IsOwnCard))]
    public bool IsSharedRecordShown => IsLoaded && !IsOwnCard;

    [DependsOn(nameof(IsSharedRecordShown))]
    [DependsOn(nameof(HasSharedMatches))]
    public bool IsNoSharedMatchesShown => IsSharedRecordShown && !HasSharedMatches;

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
        await OpenFor(_session.Nickname);
    }

    public async Task OpenFor(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        if (IsOpen && nickname == _shownNickname)
        {
            return;
        }

        _shownNickname = nickname;
        Nickname = nickname;
        HideProfile();
        IsOpen = true;
        await LoadProfile();
    }

    public async Task Reload()
    {
        if (!IsOpen)
        {
            return;
        }

        await LoadProfile();
    }

    public async Task ReloadIfShowing(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        if (nickname != _shownNickname)
        {
            return;
        }

        await Reload();
    }

    public void Close()
    {
        LinkDialog.Close();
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

    private static List<SharedMatchRowViewModel> CreateSharedMatchRows()
    {
        List<SharedMatchRowViewModel> sharedMatchRows = [];
        for (int rowIndex = FirstRowIndex; rowIndex < SharedMatchRowCount; rowIndex++)
        {
            sharedMatchRows.Add(new SharedMatchRowViewModel());
        }

        return sharedMatchRows;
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

    private async void HandleProfileOutdated(object? sender, EventArgs e)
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

    private void HandleProfileSaved(object? sender, EventArgs e)
    {
        if (IsOpen)
        {
            ShowNotice(NoticeTone.Success, Strings.ProfileEditSaved);
        }
    }

    private void HideProfile()
    {
        IconId = ProfilePolicy.FirstIconId;
        PhotoBytes = [];
        IsLoaded = false;
        Actions.Hide();
    }

    private async Task LoadProfile()
    {
        _loadNumber++;
        int loadNumber = _loadNumber;
        int answerCount = Actions.AnswerCount;
        ClearNotice();
        IsLoading = true;
        try
        {
            string sessionToken = _session.Token;
            string nickname = _shownNickname;
            PlayerProfile profile = await Task.Run(() => _profiles.GetProfile(sessionToken, nickname));
            if (loadNumber != _loadNumber)
            {
                return;
            }

            ShowProfile(profile);
            ShowActions(profile, answerCount);
            await ShowPhoto(profile.Owner, loadNumber);
        }
        catch (ProfileRejectedException ex)
        {
            _logger.Warn($"The server would not give the profile card. Rejection={ex.Rejection}", ex);
            ShowUnavailable(loadNumber);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The session ended while the profile card was loading.", ex);
            EndSession();
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached to load the profile card.", ex);
            ShowLoadFailure(loadNumber);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection was lost while the profile card was loading.", ex);
            ShowLoadFailure(loadNumber);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not load the profile card.", ex);
            ShowLoadFailure(loadNumber);
        }
        finally
        {
            if (loadNumber == _loadNumber)
            {
                IsLoading = false;
            }
        }
    }

    private void ShowUnavailable(int loadNumber)
    {
        if (loadNumber != _loadNumber)
        {
            return;
        }

        LinkDialog.Close();
        HideProfile();
        ShowNotice(NoticeTone.Error, Strings.PlayerCardPlayerNotFound);
    }

    private void ShowLoadFailure(int loadNumber)
    {
        if (loadNumber != _loadNumber)
        {
            return;
        }

        ShowNotice(NoticeTone.Error, Strings.PlayerCardLoadFailure);
        CanRetry = true;
    }

    private void HandleChallengeRequested(object? sender, ChallengeRequestedEventArgs e)
    {
        Close();
    }

    private void HandleActionsSessionEnded(object? sender, EventArgs e)
    {
        EndSession();
    }

    private void EndSession()
    {
        LinkDialog.Close();
        IsOpen = false;
        SessionEnded?.Invoke(this, EventArgs.Empty);
    }

    private async Task ShowPhoto(ProfileOwner owner, int loadNumber)
    {
        if (!owner.HasPhoto)
        {
            PhotoBytes = [];
            return;
        }

        try
        {
            string sessionToken = _session.Token;
            byte[] photoBytes = await Task.Run(() => _profiles.GetPhoto(sessionToken, owner.Nickname));
            if (loadNumber == _loadNumber)
            {
                PhotoBytes = photoBytes;
            }
        }
        catch (ProfileRejectedException ex)
        {
            ShowIconInstead(loadNumber, ex);
        }
        catch (ServerUnreachableException ex)
        {
            ShowIconInstead(loadNumber, ex);
        }
        catch (ConnectionLostException ex)
        {
            ShowIconInstead(loadNumber, ex);
        }
        catch (ServerErrorException ex)
        {
            ShowIconInstead(loadNumber, ex);
        }
    }

    private void ShowIconInstead(int loadNumber, Exception cause)
    {
        _logger.Warn("The photo of the profile card could not be read; the icon is shown.", cause);
        if (loadNumber == _loadNumber)
        {
            PhotoBytes = [];
        }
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
        IsOwnCard = profile.Relationship == FriendRelationship.OwnAccount;
        ShowSharedRecord(profile);
        IsLoaded = true;
    }

    private void ShowActions(PlayerProfile profile, int answerCount)
    {
        if (answerCount == Actions.AnswerCount)
        {
            Actions.Show(profile);
        }
    }

    private void ShowSharedRecord(PlayerProfile profile)
    {
        SharedRecord sharedRecord = profile.SharedRecord;
        HeadToHead score = sharedRecord.Score;
        string shownName = PlayerNameText.Show(profile.Owner.Nickname);
        ScoreText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.PlayerCardScoreFormat,
            score.ViewerWins,
            score.Draws,
            score.ShownPlayerWins,
            shownName);
        IReadOnlyList<SharedMatch> recentMatches = sharedRecord.RecentMatches;
        for (int rowIndex = FirstRowIndex; rowIndex < SharedMatchRows.Count; rowIndex++)
        {
            ShowSharedMatch(SharedMatchRows[rowIndex], recentMatches, rowIndex);
        }

        HasSharedMatches = recentMatches.Count > NoSharedMatches;
    }

    private static void ShowSharedMatch(
        SharedMatchRowViewModel row,
        IReadOnlyList<SharedMatch> recentMatches,
        int rowIndex)
    {
        if (rowIndex >= recentMatches.Count)
        {
            row.Hide();
            return;
        }

        row.Show(recentMatches[rowIndex]);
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
        CanRetry = false;
    }

    private void ShowNotice(NoticeTone tone, string message)
    {
        NoticeMessage = message;
        NoticeTone = tone;
    }
}
