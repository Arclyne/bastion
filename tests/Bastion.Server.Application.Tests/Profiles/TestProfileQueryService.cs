using System;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Profiles;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Profiles;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Accounts;
using Bastion.Server.Application.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Application.Tests.Profiles;

public sealed class TestProfileQueryService
{
    private const string Nickname = "luis_quo";
    private const string Email = "luis.quo@correo.mx";
    private const string FriendCode = "LUQ8T2";
    private const string ViewerNickname = "mar_rt";
    private const string ViewerFriendCode = "MRT4KQ";
    private const int GuestNumber = 4821;
    private const string GuestNickname = "Guest#4821";
    private const string GuestFriendCode = "GST4K2";
    private const string UnknownNickname = "nadie_aqui";
    private const string YouTubeLink = "https://www.youtube.com/@luisquo";
    private const string TwitchLink = "https://www.twitch.tv/luisquo";
    private const int ViewerAccountId = 7;
    private const byte ChosenIconId = 19;
    private const byte FirstPosition = 1;
    private const byte SecondPosition = 2;
    private const byte ClassicGameModeId = 1;
    private const byte QuickGameModeId = 3;
    private const short FinalEloRating = 1016;
    private const int OneMatchWon = 1;
    private const int TwoRecords = 2;

    private static readonly DateTime _now = new DateTime(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);

    private readonly FakeUnitOfWork _unitOfWork = new FakeUnitOfWork();
    private readonly FakeSessionVerifier _sessionVerifier = new FakeSessionVerifier();
    private readonly ProfileQueryService _profileQueryService;

    public TestProfileQueryService()
    {
        _profileQueryService = new ProfileQueryService(_unitOfWork, _sessionVerifier);
        _unitOfWork.GameModeRepository.ActiveGameModes.Add(CreateGameMode(ClassicGameModeId, GameModeCode.Classic));
        _unitOfWork.GameModeRepository.ActiveGameModes.Add(CreateGameMode(QuickGameModeId, GameModeCode.Quick));
    }

    [Fact]
    public void GetProfile_OwnNickname_ReturnsSelfRelationship()
    {
        Account account = AddActiveAccount();
        var ownIdentity = new PlayerIdentity(account.AccountId, Nickname, FriendCode);
        _sessionVerifier.Add(FakeSessionTokenGenerator.Token, ownIdentity);

        PlayerProfile profile = _profileQueryService.GetProfile(FakeSessionTokenGenerator.Token, Nickname, _now);

        Assert.Equal(FriendRelationship.OwnAccount, profile.Relationship);
    }

    [Fact]
    public void GetProfile_OtherPlayer_ReturnsNoRelationship()
    {
        AddActiveAccount();
        AddViewer();

        PlayerProfile profile = _profileQueryService.GetProfile(FakeSessionTokenGenerator.Token, Nickname, _now);

        Assert.Equal(FriendRelationship.None, profile.Relationship);
    }

    [Fact]
    public void GetProfile_ChosenIcon_ReturnsTheIcon()
    {
        Account account = AddActiveAccount();
        account.ChangeIcon(ChosenIconId);
        AddViewer();

        PlayerProfile profile = _profileQueryService.GetProfile(FakeSessionTokenGenerator.Token, Nickname, _now);

        Assert.Equal(ChosenIconId, profile.Owner.IconId);
    }

    [Fact]
    public void GetProfile_SavedLinks_ReturnsThemInTheirOrder()
    {
        Account account = AddActiveAccount();
        var firstLink = new SocialLink(account.AccountId, FirstPosition, YouTubeLink);
        var secondLink = new SocialLink(account.AccountId, SecondPosition, TwitchLink);
        _unitOfWork.SocialLinkRepository.Add(firstLink);
        _unitOfWork.SocialLinkRepository.Add(secondLink);
        AddViewer();

        PlayerProfile profile = _profileQueryService.GetProfile(FakeSessionTokenGenerator.Token, Nickname, _now);

        string[] expectedLinks = [YouTubeLink, TwitchLink];
        Assert.Equal(expectedLinks, profile.Showcase.Links);
    }

    [Fact]
    public void GetProfile_TwoActiveModes_ReturnsOneRecordForEach()
    {
        AddActiveAccount();
        AddViewer();

        PlayerProfile profile = _profileQueryService.GetProfile(FakeSessionTokenGenerator.Token, Nickname, _now);

        Assert.Equal(TwoRecords, profile.Showcase.ModeRecords.Count);
    }

    [Fact]
    public void GetProfile_UnplayedMode_ReturnsTheStartingRating()
    {
        AddActiveAccount();
        AddViewer();

        PlayerProfile profile = _profileQueryService.GetProfile(FakeSessionTokenGenerator.Token, Nickname, _now);

        ModeRecord classicRecord = FindRecord(profile, GameModeCode.Classic);
        Assert.Equal(ModeStatistic.DefaultEloRating, classicRecord.Statistic.EloRating);
    }

    [Fact]
    public void GetProfile_PlayedMode_ReturnsTheSavedRecord()
    {
        Account account = AddActiveAccount();
        var quickStatistic = ModeStatistic.StartFor(account.AccountId, QuickGameModeId);
        quickStatistic.RecordMatch(ParticipationResult.Won, FinalEloRating, _now);
        _unitOfWork.ModeStatisticRepository.Add(quickStatistic);
        AddViewer();

        PlayerProfile profile = _profileQueryService.GetProfile(FakeSessionTokenGenerator.Token, Nickname, _now);

        ModeRecord quickRecord = FindRecord(profile, GameModeCode.Quick);
        Assert.Equal(OneMatchWon, quickRecord.Statistic.MatchesWon);
    }

    [Fact]
    public void GetProfile_Guest_ReturnsNoRecords()
    {
        var guest = Account.CreateGuest(GuestNumber, GuestFriendCode, _now);
        _unitOfWork.AccountRepository.AddAccount(guest);
        AddViewer();

        PlayerProfile profile = _profileQueryService.GetProfile(FakeSessionTokenGenerator.Token, GuestNickname, _now);

        Assert.Empty(profile.Showcase.ModeRecords);
    }

    [Fact]
    public void GetProfile_Guest_MarksTheOwnerAsGuest()
    {
        var guest = Account.CreateGuest(GuestNumber, GuestFriendCode, _now);
        _unitOfWork.AccountRepository.AddAccount(guest);
        AddViewer();

        PlayerProfile profile = _profileQueryService.GetProfile(FakeSessionTokenGenerator.Token, GuestNickname, _now);

        Assert.True(profile.Owner.IsGuest);
    }

    [Fact]
    public void GetProfile_UnknownNickname_ThrowsPlayerNotFound()
    {
        AddActiveAccount();
        AddViewer();
        Action getProfile = () => _profileQueryService.GetProfile(
            FakeSessionTokenGenerator.Token,
            UnknownNickname,
            _now);

        Exception? exception = Record.Exception(getProfile);

        var rejection = exception as ProfileRejectedException;
        Assert.Equal(ProfileRejection.PlayerNotFound, rejection?.Rejection);
    }

    [Fact]
    public void GetProfile_AccountNotActive_ThrowsPlayerNotFound()
    {
        Account pendingAccount = AccountSampleFactory.CreatePending(Nickname, Email);
        _unitOfWork.AccountRepository.AddAccount(pendingAccount);
        AddViewer();
        Action getProfile = () => _profileQueryService.GetProfile(FakeSessionTokenGenerator.Token, Nickname, _now);

        Exception? exception = Record.Exception(getProfile);

        var rejection = exception as ProfileRejectedException;
        Assert.Equal(ProfileRejection.PlayerNotFound, rejection?.Rejection);
    }

    [Fact]
    public void GetProfile_ClosedSession_ThrowsInvalidSessionException()
    {
        AddActiveAccount();
        Action getProfile = () => _profileQueryService.GetProfile(FakeSessionTokenGenerator.Token, Nickname, _now);

        Assert.Throws<InvalidSessionException>(getProfile);
    }

    [Fact]
    public void GetProfile_GuestSession_ThrowsGuestAccountException()
    {
        AddActiveAccount();
        _sessionVerifier.AddGuest(FakeSessionTokenGenerator.Token);
        Action getProfile = () => _profileQueryService.GetProfile(FakeSessionTokenGenerator.Token, Nickname, _now);

        Assert.Throws<GuestAccountException>(getProfile);
    }

    private static GameMode CreateGameMode(byte gameModeId, GameModeCode code)
    {
        return new GameMode
        {
            GameModeId = gameModeId,
            Code = code,
            IsActive = true,
        };
    }

    private static ModeRecord FindRecord(PlayerProfile profile, GameModeCode code)
    {
        return profile.Showcase.ModeRecords.First(record => record.GameModeCode == code);
    }

    private Account AddActiveAccount()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        account.Activate();
        _unitOfWork.AccountRepository.AddAccount(account);
        return account;
    }

    private void AddViewer()
    {
        var viewer = new PlayerIdentity(ViewerAccountId, ViewerNickname, ViewerFriendCode);
        _sessionVerifier.Add(FakeSessionTokenGenerator.Token, viewer);
    }
}
