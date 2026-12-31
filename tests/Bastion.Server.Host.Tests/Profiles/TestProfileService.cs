using System;
using System.Linq;
using Bastion.Contracts.Friends;
using Bastion.Contracts.Leaderboards;
using Bastion.Contracts.Profiles;
using Bastion.Contracts.Sessions;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.HeadToHead;
using Bastion.Domain.Sessions;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Friends.Search;
using Bastion.Server.Application.Profiles;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Profiles;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using ContractEndReason = Bastion.Contracts.Matches.MatchEndReason;
using ModeRecordSummary = (Bastion.Contracts.Leaderboards.LeaderboardGameMode GameMode, short EloRating, int MatchesPlayed, int MatchesWon, int MatchesLost);
using OwnerSummary = (string? Nickname, byte IconId, string? PhotoId, bool IsGuest, string? FriendCode);
using SharedMatchRow = (Bastion.Contracts.Leaderboards.LeaderboardGameMode GameMode, Bastion.Contracts.Matches.MatchEndReason EndReason, System.DateTime EndedAt, Bastion.Contracts.Profiles.HeadToHeadResult Result);

namespace Bastion.Server.Host.Tests.Profiles;

public sealed class TestProfileService
{
    private const string SessionToken = "open-session-token";
    private const string CallerAddressOutsideCall = "0.0.0.0";
    private const string Nickname = "marta_muros";
    private const string FriendCode = "MRT4KQ";
    private const string PhotoId = "photo-marta";
    private const string SavedPhotoId = "photo-luis";
    private const string FirstLink = "https://www.twitch.tv/marta_muros";
    private const string SecondLink = "https://www.youtube.com/@marta_muros";
    private const byte IconId = 4;
    private const byte SavedIconId = 6;
    private const int ShownAccountId = 9;
    private const byte ClassicModeId = 1;
    private const byte QuickModeId = 3;
    private const short FirstEloChange = 16;
    private const short SecondEloChange = -12;
    private const short ThirdEloChange = 14;
    private const short ExpectedElo = 1018;
    private const int ExpectedMatchesPlayed = 3;
    private const int ExpectedMatchesWon = 2;
    private const int ExpectedMatchesLost = 1;
    private const int NoMatches = 0;
    private const int ViewerWins = 3;
    private const int ShownPlayerWins = 2;
    private const int Draws = 1;
    private const int FirstRejectedLinkPosition = 0;
    private const int SecondRejectedLinkPosition = 2;
    private const ProfileRejection UnknownRejection = (ProfileRejection)99;
    private const HeadToHeadOutcome UnknownOutcome = (HeadToHeadOutcome)99;
    private const GameModeCode UnknownGameModeCode = (GameModeCode)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _firstEndedAt = new(2026, 12, 7, 20, 15, 0, DateTimeKind.Utc);
    private static readonly DateTime _secondEndedAt = new(2026, 12, 8, 21, 40, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new(CallerAddressOutsideCall, string.Empty, string.Empty);
    private static readonly SessionAttempt _sessionAttempt = new(SessionToken, _connection, _now);
    private static readonly string[] _links = [FirstLink, SecondLink];
    private static readonly byte[] _photo = [137, 80, 78, 71];
    private static readonly ProfileContent _content = new()
    {
        IconId = IconId,
        Links = _links,
    };

    private readonly IProfilePhotoService _profilePhotoService = Substitute.For<IProfilePhotoService>();
    private readonly IProfileEditService _profileEditService = Substitute.For<IProfileEditService>();
    private readonly IProfileQueryService _profileQueryService = Substitute.For<IProfileQueryService>();
    private readonly ProfileService _profileService;

    public TestProfileService()
    {
        var savedProfile = new EditableProfile(IconId, []);
        _profileEditService.GetEditableProfile(default!, default).ReturnsForAnyArgs(savedProfile);
        _profileEditService.SaveProfile(default!, default!).ReturnsForAnyArgs(savedProfile);
        _profileQueryService.GetProfile(default!, default!, default).ReturnsForAnyArgs(CreateProfile());
        var clock = new FixedTimeProvider(_now);
        _profileService = new ProfileService(_profilePhotoService, _profileEditService, _profileQueryService, clock);
    }

    public static TheoryData<ProfileRejection, ProfileRejectionReason> Rejections => new()
    {
        { ProfileRejection.GuestAccount, ProfileRejectionReason.GuestAccount },
        { ProfileRejection.UnknownIcon, ProfileRejectionReason.UnknownIcon },
        { ProfileRejection.TooManyLinks, ProfileRejectionReason.TooManyLinks },
        { ProfileRejection.InvalidLinks, ProfileRejectionReason.InvalidLinks },
        { ProfileRejection.PlayerNotFound, ProfileRejectionReason.PlayerNotFound },
        { ProfileRejection.InvalidPhoto, ProfileRejectionReason.InvalidPhoto },
        { ProfileRejection.NoPhoto, ProfileRejectionReason.NoPhoto },
    };

    public static TheoryData<GameModeCode, LeaderboardGameMode> GameModes => new()
    {
        { GameModeCode.Classic, LeaderboardGameMode.Classic },
        { GameModeCode.FourPlayers, LeaderboardGameMode.FourPlayers },
        { GameModeCode.Quick, LeaderboardGameMode.Quick },
    };

    public static TheoryData<HeadToHeadOutcome, HeadToHeadResult> Outcomes => new()
    {
        { HeadToHeadOutcome.FirstPlayerWon, HeadToHeadResult.ViewerWon },
        { HeadToHeadOutcome.SecondPlayerWon, HeadToHeadResult.ShownPlayerWon },
        { HeadToHeadOutcome.Draw, HeadToHeadResult.Draw },
    };

    [Fact]
    public void GetEditableProfile_SessionToken_AsksWithSameTokenAndClockTime()
    {
        _profileService.GetEditableProfile(SessionToken);

        _profileEditService.Received(1).GetEditableProfile(SessionToken, _now);
    }

    [Fact]
    public void GetEditableProfile_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action getEditableProfile = () => _profileService.GetEditableProfile(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(getEditableProfile);
    }

    [Fact]
    public void GetEditableProfile_InvalidSession_ThrowsInvalidSessionFault()
    {
        _profileEditService.GetEditableProfile(default!, default).ThrowsForAnyArgs(new InvalidSessionException());

        Action getEditableProfile = () => _profileService.GetEditableProfile(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(getEditableProfile);
    }

    [Fact]
    public void GetEditableProfile_GuestAccount_ThrowsGuestAccountRejection()
    {
        _profileEditService.GetEditableProfile(default!, default).ThrowsForAnyArgs(new GuestAccountException());

        Action getEditableProfile = () => _profileService.GetEditableProfile(SessionToken);

        Assert.Equal(ProfileRejectionReason.GuestAccount, RecordRejectionReason(getEditableProfile));
    }

    [Fact]
    public void GetEditableProfile_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _profileEditService.GetEditableProfile(default!, default).ThrowsForAnyArgs(new FakeDbException());

        Action getEditableProfile = () => _profileService.GetEditableProfile(SessionToken);

        Assert.Throws<FakeDbException>(getEditableProfile);
    }

    [Fact]
    public void GetEditableProfile_StoredProfile_ReturnsSameIconAndPhoto()
    {
        var profile = new EditableProfile(IconId, _links) { PhotoId = PhotoId };
        _profileEditService.GetEditableProfile(default!, default).ReturnsForAnyArgs(profile);

        ProfileContent content = _profileService.GetEditableProfile(SessionToken);

        Assert.Equal((IconId, PhotoId), (content.IconId, content.PhotoId));
    }

    [Fact]
    public void GetEditableProfile_StoredProfile_ReturnsSameLinks()
    {
        var profile = new EditableProfile(IconId, _links);
        _profileEditService.GetEditableProfile(default!, default).ReturnsForAnyArgs(profile);

        ProfileContent content = _profileService.GetEditableProfile(SessionToken);

        Assert.Equal(_links, content.Links);
    }

    [Fact]
    public void SaveProfile_Profile_AsksWithCallerSessionAttempt()
    {
        _profileService.SaveProfile(SessionToken, _content);

        _profileEditService.Received(1).SaveProfile(_sessionAttempt, Arg.Any<EditableProfile>());
    }

    [Fact]
    public void SaveProfile_Profile_AsksWithSameIcon()
    {
        _profileService.SaveProfile(SessionToken, _content);

        _profileEditService.Received(1).SaveProfile(
            Arg.Any<SessionAttempt>(),
            Arg.Is<EditableProfile>(profile => profile.IconId == IconId));
    }

    [Fact]
    public void SaveProfile_Profile_AsksWithSameLinks()
    {
        _profileService.SaveProfile(SessionToken, _content);

        _profileEditService.Received(1).SaveProfile(
            Arg.Any<SessionAttempt>(),
            Arg.Is<EditableProfile>(profile => profile.Links.SequenceEqual(_links)));
    }

    [Fact]
    public void SaveProfile_NullLinks_AsksWithNoLinks()
    {
        var content = new ProfileContent { IconId = IconId };

        _profileService.SaveProfile(SessionToken, content);

        _profileEditService.Received(1).SaveProfile(
            Arg.Any<SessionAttempt>(),
            Arg.Is<EditableProfile>(profile => profile.Links.Count == 0));
    }

    [Fact]
    public void SaveProfile_NullLinkAmongOthers_AsksWithAnEmptyLink()
    {
        var content = new ProfileContent { IconId = IconId, Links = [FirstLink, null!] };
        string[] expectedLinks = [FirstLink, string.Empty];

        _profileService.SaveProfile(SessionToken, content);

        _profileEditService.Received(1).SaveProfile(
            Arg.Any<SessionAttempt>(),
            Arg.Is<EditableProfile>(profile => profile.Links.SequenceEqual(expectedLinks)));
    }

    [Fact]
    public void SaveProfile_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action saveProfile = () => _profileService.SaveProfile(null, _content);

        Assert.Throws<FaultException<InvalidSessionFault>>(saveProfile);
    }

    [Fact]
    public void SaveProfile_NullProfile_ThrowsInvalidLinksRejection()
    {
        Action saveProfile = () => _profileService.SaveProfile(SessionToken, null);

        Assert.Equal(ProfileRejectionReason.InvalidLinks, RecordRejectionReason(saveProfile));
    }

    [Fact]
    public void SaveProfile_InvalidSession_ThrowsInvalidSessionFault()
    {
        _profileEditService.SaveProfile(default!, default!).ThrowsForAnyArgs(new InvalidSessionException());

        Action saveProfile = () => _profileService.SaveProfile(SessionToken, _content);

        Assert.Throws<FaultException<InvalidSessionFault>>(saveProfile);
    }

    [Fact]
    public void SaveProfile_GuestAccount_ThrowsGuestAccountRejection()
    {
        _profileEditService.SaveProfile(default!, default!).ThrowsForAnyArgs(new GuestAccountException());

        Action saveProfile = () => _profileService.SaveProfile(SessionToken, _content);

        Assert.Equal(ProfileRejectionReason.GuestAccount, RecordRejectionReason(saveProfile));
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void SaveProfile_Rejected_ThrowsSameReason(ProfileRejection rejection, ProfileRejectionReason expectedReason)
    {
        _profileEditService.SaveProfile(default!, default!)
            .ThrowsForAnyArgs(new ProfileRejectedException(rejection, []));

        Action saveProfile = () => _profileService.SaveProfile(SessionToken, _content);

        Assert.Equal(expectedReason, RecordRejectionReason(saveProfile));
    }

    [Fact]
    public void SaveProfile_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _profileEditService.SaveProfile(default!, default!)
            .ThrowsForAnyArgs(new ProfileRejectedException(UnknownRejection, []));

        Action saveProfile = () => _profileService.SaveProfile(SessionToken, _content);

        Assert.Throws<ArgumentOutOfRangeException>(saveProfile);
    }

    [Fact]
    public void SaveProfile_RejectedLinks_ThrowsSameLinkPositions()
    {
        int[] rejectedLinkPositions = [FirstRejectedLinkPosition, SecondRejectedLinkPosition];
        _profileEditService.SaveProfile(default!, default!)
            .ThrowsForAnyArgs(new ProfileRejectedException(ProfileRejection.InvalidLinks, rejectedLinkPositions));

        Action saveProfile = () => _profileService.SaveProfile(SessionToken, _content);

        Assert.Equal(rejectedLinkPositions, RecordRejectedLinkPositions(saveProfile));
    }

    [Fact]
    public void SaveProfile_SavedProfile_ReturnsSavedIconAndPhoto()
    {
        var savedProfile = new EditableProfile(SavedIconId, _links) { PhotoId = SavedPhotoId };
        _profileEditService.SaveProfile(default!, default!).ReturnsForAnyArgs(savedProfile);

        ProfileContent content = _profileService.SaveProfile(SessionToken, _content);

        Assert.Equal((SavedIconId, SavedPhotoId), (content.IconId, content.PhotoId));
    }

    [Fact]
    public void GetProfile_Nickname_AsksWithSameTokenNicknameAndClockTime()
    {
        _profileService.GetProfile(SessionToken, Nickname);

        _profileQueryService.Received(1).GetProfile(SessionToken, Nickname, _now);
    }

    [Fact]
    public void GetProfile_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action getProfile = () => _profileService.GetProfile(null, Nickname);

        Assert.Throws<FaultException<InvalidSessionFault>>(getProfile);
    }

    [Fact]
    public void GetProfile_NullNickname_ThrowsPlayerNotFoundRejection()
    {
        Action getProfile = () => _profileService.GetProfile(SessionToken, null);

        Assert.Equal(ProfileRejectionReason.PlayerNotFound, RecordRejectionReason(getProfile));
    }

    [Fact]
    public void GetProfile_InvalidSession_ThrowsInvalidSessionFault()
    {
        _profileQueryService.GetProfile(default!, default!, default).ThrowsForAnyArgs(new InvalidSessionException());

        Action getProfile = () => _profileService.GetProfile(SessionToken, Nickname);

        Assert.Throws<FaultException<InvalidSessionFault>>(getProfile);
    }

    [Fact]
    public void GetProfile_GuestAccount_ThrowsGuestAccountRejection()
    {
        _profileQueryService.GetProfile(default!, default!, default).ThrowsForAnyArgs(new GuestAccountException());

        Action getProfile = () => _profileService.GetProfile(SessionToken, Nickname);

        Assert.Equal(ProfileRejectionReason.GuestAccount, RecordRejectionReason(getProfile));
    }

    [Fact]
    public void GetProfile_UnknownNickname_ThrowsPlayerNotFoundRejection()
    {
        _profileQueryService.GetProfile(default!, default!, default)
            .ThrowsForAnyArgs(new ProfileRejectedException(ProfileRejection.PlayerNotFound, []));

        Action getProfile = () => _profileService.GetProfile(SessionToken, Nickname);

        Assert.Equal(ProfileRejectionReason.PlayerNotFound, RecordRejectionReason(getProfile));
    }

    [Fact]
    public void GetProfile_RegisteredPlayer_ReturnsSameOwner()
    {
        _profileQueryService.GetProfile(default!, default!, default).ReturnsForAnyArgs(CreateProfile());

        PlayerProfileCard card = _profileService.GetProfile(SessionToken, Nickname);

        Assert.Equal((Nickname, IconId, PhotoId, false, FriendCode), SummarizeOwner(card));
    }

    [Fact]
    public void GetProfile_GuestPlayer_ReturnsGuestCard()
    {
        var guestOwner = new ProfileOwner(Nickname, IconId, isGuest: true);
        var guestProfile = new PlayerProfile(guestOwner, new ProfileShowcase([], []), FriendRelationship.None);
        _profileQueryService.GetProfile(default!, default!, default).ReturnsForAnyArgs(guestProfile);

        PlayerProfileCard card = _profileService.GetProfile(SessionToken, Nickname);

        Assert.True(card.IsGuest);
    }

    [Fact]
    public void GetProfile_RegisteredPlayer_ReturnsSameLinks()
    {
        _profileQueryService.GetProfile(default!, default!, default).ReturnsForAnyArgs(CreateProfile());

        PlayerProfileCard card = _profileService.GetProfile(SessionToken, Nickname);

        Assert.Equal(_links, card.Links);
    }

    [Fact]
    public void GetProfile_Friend_ReturnsFriendsRelationship()
    {
        _profileQueryService.GetProfile(default!, default!, default).ReturnsForAnyArgs(CreateProfile());

        PlayerProfileCard card = _profileService.GetProfile(SessionToken, Nickname);

        Assert.Equal(PlayerRelationship.Friends, card.Relationship);
    }

    [Fact]
    public void GetProfile_ModeRecords_ReturnsSameRecordsInOrder()
    {
        _profileQueryService.GetProfile(default!, default!, default).ReturnsForAnyArgs(CreateProfile());
        ModeRecordSummary[] expectedRecords =
        [
            (LeaderboardGameMode.Classic, ExpectedElo, ExpectedMatchesPlayed, ExpectedMatchesWon, ExpectedMatchesLost),
            (LeaderboardGameMode.Quick, ModeStatistic.DefaultEloRating, NoMatches, NoMatches, NoMatches),
        ];

        PlayerProfileCard card = _profileService.GetProfile(SessionToken, Nickname);

        Assert.Equal(expectedRecords, SummarizeModeRecords(card));
    }

    [Theory]
    [MemberData(nameof(GameModes))]
    public void GetProfile_ModeRecordGameMode_ReturnsSameGameMode(
        GameModeCode gameModeCode,
        LeaderboardGameMode expectedGameMode)
    {
        var modeRecord = new ModeRecord(gameModeCode, ModeStatistic.StartFor(ShownAccountId, ClassicModeId));
        _profileQueryService.GetProfile(default!, default!, default)
            .ReturnsForAnyArgs(CreateProfileWithModeRecord(modeRecord));

        PlayerProfileCard card = _profileService.GetProfile(SessionToken, Nickname);

        Assert.Equal(expectedGameMode, card.ModeRecords?.Single().GameMode);
    }

    [Fact]
    public void GetProfile_UnknownGameMode_ThrowsArgumentOutOfRangeException()
    {
        var modeRecord = new ModeRecord(UnknownGameModeCode, ModeStatistic.StartFor(ShownAccountId, ClassicModeId));
        _profileQueryService.GetProfile(default!, default!, default)
            .ReturnsForAnyArgs(CreateProfileWithModeRecord(modeRecord));

        Action getProfile = () => _profileService.GetProfile(SessionToken, Nickname);

        Assert.Throws<ArgumentOutOfRangeException>(getProfile);
    }

    [Fact]
    public void GetProfile_SharedRecord_ReturnsSameScore()
    {
        _profileQueryService.GetProfile(default!, default!, default).ReturnsForAnyArgs(CreateProfile());

        PlayerProfileCard card = _profileService.GetProfile(SessionToken, Nickname);

        Assert.Equal((ViewerWins, ShownPlayerWins, Draws), (card.ViewerWins, card.ShownPlayerWins, card.Draws));
    }

    [Fact]
    public void GetProfile_SharedRecord_ReturnsSameMatchesInOrder()
    {
        _profileQueryService.GetProfile(default!, default!, default).ReturnsForAnyArgs(CreateProfile());
        SharedMatchRow[] expectedMatches =
        [
            (LeaderboardGameMode.Classic, ContractEndReason.Goal, _firstEndedAt, HeadToHeadResult.ViewerWon),
            (LeaderboardGameMode.Quick, ContractEndReason.Abandonment, _secondEndedAt, HeadToHeadResult.ShownPlayerWon),
        ];

        PlayerProfileCard card = _profileService.GetProfile(SessionToken, Nickname);

        Assert.Equal(expectedMatches, SummarizeSharedMatches(card));
    }

    [Theory]
    [MemberData(nameof(Outcomes))]
    public void GetProfile_SharedMatchOutcome_ReturnsSameResult(HeadToHeadOutcome outcome, HeadToHeadResult expectedResult)
    {
        var sharedMatch = new SharedMatchSummary(GameModeCode.Classic, MatchEndReason.Goal, _firstEndedAt, outcome);
        _profileQueryService.GetProfile(default!, default!, default)
            .ReturnsForAnyArgs(CreateProfileWithSharedMatch(sharedMatch));

        PlayerProfileCard card = _profileService.GetProfile(SessionToken, Nickname);

        Assert.Equal(expectedResult, card.SharedMatches?.Single().Result);
    }

    [Fact]
    public void GetProfile_UnknownOutcome_ThrowsArgumentOutOfRangeException()
    {
        var sharedMatch = new SharedMatchSummary(GameModeCode.Classic, MatchEndReason.Goal, _firstEndedAt, UnknownOutcome);
        _profileQueryService.GetProfile(default!, default!, default)
            .ReturnsForAnyArgs(CreateProfileWithSharedMatch(sharedMatch));

        Action getProfile = () => _profileService.GetProfile(SessionToken, Nickname);

        Assert.Throws<ArgumentOutOfRangeException>(getProfile);
    }

    [Fact]
    public void ChangePhoto_Photo_AsksWithCallerSessionAttempt()
    {
        _profileService.ChangePhoto(SessionToken, _photo);

        _profilePhotoService.Received(1).ChangePhoto(_sessionAttempt, Arg.Any<byte[]>());
    }

    [Fact]
    public void ChangePhoto_Photo_AsksWithSamePhoto()
    {
        _profileService.ChangePhoto(SessionToken, _photo);

        _profilePhotoService.Received(1).ChangePhoto(Arg.Any<SessionAttempt>(), _photo);
    }

    [Fact]
    public void ChangePhoto_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action changePhoto = () => _profileService.ChangePhoto(null, _photo);

        Assert.Throws<FaultException<InvalidSessionFault>>(changePhoto);
    }

    [Fact]
    public void ChangePhoto_NullPhoto_ThrowsInvalidPhotoRejection()
    {
        Action changePhoto = () => _profileService.ChangePhoto(SessionToken, null);

        Assert.Equal(ProfileRejectionReason.InvalidPhoto, RecordRejectionReason(changePhoto));
    }

    [Fact]
    public void ChangePhoto_GuestAccount_ThrowsGuestAccountRejection()
    {
        _profilePhotoService.ChangePhoto(default!, default!).ThrowsForAnyArgs(new GuestAccountException());

        Action changePhoto = () => _profileService.ChangePhoto(SessionToken, _photo);

        Assert.Equal(ProfileRejectionReason.GuestAccount, RecordRejectionReason(changePhoto));
    }

    [Fact]
    public void ChangePhoto_InvalidPhoto_ThrowsInvalidPhotoRejection()
    {
        _profilePhotoService.ChangePhoto(default!, default!)
            .ThrowsForAnyArgs(new ProfileRejectedException(ProfileRejection.InvalidPhoto, []));

        Action changePhoto = () => _profileService.ChangePhoto(SessionToken, _photo);

        Assert.Equal(ProfileRejectionReason.InvalidPhoto, RecordRejectionReason(changePhoto));
    }

    [Fact]
    public void ChangePhoto_PhotoFolderFailure_ThrowsUntypedFault()
    {
        _profilePhotoService.ChangePhoto(default!, default!).ThrowsForAnyArgs(new ProfilePhotoFolderException());

        Action changePhoto = () => _profileService.ChangePhoto(SessionToken, _photo);

        Assert.Throws<FaultException>(changePhoto);
    }

    [Fact]
    public void ChangePhoto_SavedPhoto_ReturnsSamePhotoId()
    {
        _profilePhotoService.ChangePhoto(default!, default!).ReturnsForAnyArgs(PhotoId);

        string photoId = _profileService.ChangePhoto(SessionToken, _photo);

        Assert.Equal(PhotoId, photoId);
    }

    [Fact]
    public void RemovePhoto_SessionToken_AsksWithSameTokenAndClockTime()
    {
        _profileService.RemovePhoto(SessionToken);

        _profilePhotoService.Received(1).RemovePhoto(SessionToken, _now);
    }

    [Fact]
    public void RemovePhoto_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action removePhoto = () => _profileService.RemovePhoto(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(removePhoto);
    }

    [Fact]
    public void RemovePhoto_InvalidSession_ThrowsInvalidSessionFault()
    {
        _profilePhotoService
            .WhenForAnyArgs(service => service.RemovePhoto(default!, default))
            .Throw(new InvalidSessionException());

        Action removePhoto = () => _profileService.RemovePhoto(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(removePhoto);
    }

    [Fact]
    public void RemovePhoto_GuestAccount_ThrowsGuestAccountRejection()
    {
        _profilePhotoService
            .WhenForAnyArgs(service => service.RemovePhoto(default!, default))
            .Throw(new GuestAccountException());

        Action removePhoto = () => _profileService.RemovePhoto(SessionToken);

        Assert.Equal(ProfileRejectionReason.GuestAccount, RecordRejectionReason(removePhoto));
    }

    [Fact]
    public void GetPhoto_Nickname_AsksWithSameTokenNicknameAndClockTime()
    {
        _profileService.GetPhoto(SessionToken, Nickname);

        _profilePhotoService.Received(1).GetPhoto(SessionToken, Nickname, _now);
    }

    [Fact]
    public void GetPhoto_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action getPhoto = () => _profileService.GetPhoto(null, Nickname);

        Assert.Throws<FaultException<InvalidSessionFault>>(getPhoto);
    }

    [Fact]
    public void GetPhoto_NullNickname_ThrowsPlayerNotFoundRejection()
    {
        Action getPhoto = () => _profileService.GetPhoto(SessionToken, null);

        Assert.Equal(ProfileRejectionReason.PlayerNotFound, RecordRejectionReason(getPhoto));
    }

    [Fact]
    public void GetPhoto_InvalidSession_ThrowsInvalidSessionFault()
    {
        _profilePhotoService.GetPhoto(default!, default!, default).ThrowsForAnyArgs(new InvalidSessionException());

        Action getPhoto = () => _profileService.GetPhoto(SessionToken, Nickname);

        Assert.Throws<FaultException<InvalidSessionFault>>(getPhoto);
    }

    [Fact]
    public void GetPhoto_NoPhoto_ThrowsNoPhotoRejection()
    {
        _profilePhotoService.GetPhoto(default!, default!, default)
            .ThrowsForAnyArgs(new ProfileRejectedException(ProfileRejection.NoPhoto, []));

        Action getPhoto = () => _profileService.GetPhoto(SessionToken, Nickname);

        Assert.Equal(ProfileRejectionReason.NoPhoto, RecordRejectionReason(getPhoto));
    }

    [Fact]
    public void GetPhoto_PhotoFolderFailure_ThrowsUntypedFault()
    {
        _profilePhotoService.GetPhoto(default!, default!, default).ThrowsForAnyArgs(new ProfilePhotoFolderException());

        Action getPhoto = () => _profileService.GetPhoto(SessionToken, Nickname);

        Assert.Throws<FaultException>(getPhoto);
    }

    [Fact]
    public void GetPhoto_StoredPhoto_ReturnsSameBytes()
    {
        _profilePhotoService.GetPhoto(default!, default!, default).ReturnsForAnyArgs(_photo);

        byte[] photo = _profileService.GetPhoto(SessionToken, Nickname);

        Assert.Equal(_photo, photo);
    }

    private static PlayerProfile CreateProfile()
    {
        var owner = new ProfileOwner(Nickname, IconId, isGuest: false)
        {
            PhotoId = PhotoId,
            FriendCode = FriendCode,
        };
        ModeRecord[] modeRecords =
        [
            new(GameModeCode.Classic, CreatePlayedStatistic()),
            new(GameModeCode.Quick, ModeStatistic.StartFor(ShownAccountId, QuickModeId)),
        ];
        SharedMatchSummary[] sharedMatches =
        [
            new(GameModeCode.Classic, MatchEndReason.Goal, _firstEndedAt, HeadToHeadOutcome.FirstPlayerWon),
            new(GameModeCode.Quick, MatchEndReason.Abandonment, _secondEndedAt, HeadToHeadOutcome.SecondPlayerWon),
        ];
        var score = new HeadToHeadScore(ViewerWins, ShownPlayerWins, Draws);
        return new PlayerProfile(owner, new ProfileShowcase(_links, modeRecords), FriendRelationship.AlreadyFriends)
        {
            SharedRecord = new SharedRecord(score, sharedMatches),
        };
    }

    private static ModeStatistic CreatePlayedStatistic()
    {
        var statistic = ModeStatistic.StartFor(ShownAccountId, ClassicModeId);
        statistic.RecordMatch(ParticipationResult.Won, FirstEloChange, _firstEndedAt);
        statistic.RecordMatch(ParticipationResult.Lost, SecondEloChange, _firstEndedAt);
        statistic.RecordMatch(ParticipationResult.Won, ThirdEloChange, _secondEndedAt);
        return statistic;
    }

    private static PlayerProfile CreateProfileWithModeRecord(ModeRecord modeRecord)
    {
        var owner = new ProfileOwner(Nickname, IconId, isGuest: false);
        return new PlayerProfile(owner, new ProfileShowcase([], [modeRecord]), FriendRelationship.None);
    }

    private static PlayerProfile CreateProfileWithSharedMatch(SharedMatchSummary sharedMatch)
    {
        var owner = new ProfileOwner(Nickname, IconId, isGuest: false);
        var score = new HeadToHeadScore(ViewerWins, ShownPlayerWins, Draws);
        return new PlayerProfile(owner, new ProfileShowcase([], []), FriendRelationship.None)
        {
            SharedRecord = new SharedRecord(score, [sharedMatch]),
        };
    }

    private static ProfileRejectionReason? RecordRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<ProfileRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private static int[] RecordRejectedLinkPositions(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<ProfileRejectedFault>;
        return rejection?.Detail.RejectedLinkPositions ?? [];
    }

    private static OwnerSummary SummarizeOwner(PlayerProfileCard card)
    {
        return (card.Nickname, card.IconId, card.PhotoId, card.IsGuest, card.FriendCode);
    }

    private static ModeRecordSummary[] SummarizeModeRecords(PlayerProfileCard card)
    {
        ProfileModeRecord[] modeRecords = card.ModeRecords ?? [];
        return
        [
            .. modeRecords
                .Select(record => (record.GameMode, record.EloRating, record.MatchesPlayed, record.MatchesWon, record.MatchesLost)),
        ];
    }

    private static SharedMatchRow[] SummarizeSharedMatches(PlayerProfileCard card)
    {
        SharedMatchEntry[] sharedMatches = card.SharedMatches ?? [];
        return
        [
            .. sharedMatches
                .Select(match => (match.GameMode, match.EndReason, match.EndedAt, match.Result)),
        ];
    }
}
