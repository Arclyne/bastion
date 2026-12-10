using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Friends;
using Bastion.Contracts.Leaderboards;
using Bastion.Contracts.Matches;
using Bastion.Contracts.Profiles;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Profiles;

public sealed class TestProfileClient
{
    private const string SessionToken = "session-token";
    private const byte IconId = 3;
    private const byte SavedIconId = 5;
    private const string PhotoId = "photo-42";
    private const string Nickname = "marta_muros";
    private const string FriendCode = "MA3R7T";
    private const string FirstLink = "https://example.com/marta";
    private const string SecondLink = "https://example.org/muros";
    private const int RejectedLinkPosition = 1;
    private const int PhotoLength = 3;
    private const short EloRating = 1250;
    private const int MatchesPlayed = 40;
    private const int MatchesWon = 22;
    private const int ViewerWins = 3;
    private const int ShownPlayerWins = 2;
    private const int Draws = 1;
    private const HeadToHeadResult UnknownResult = (HeadToHeadResult)99;
    private const ProfileRejectionReason UnknownReason = (ProfileRejectionReason)99;

    private static readonly EditableProfile _profileWithoutLinks = new(IconId, []);
    private static readonly string[] _links = [FirstLink, SecondLink];
    private static readonly byte[] _photo = new byte[PhotoLength];
    private static readonly DateTime _endedAt = new(2026, 12, 8, 21, 0, 0, DateTimeKind.Utc);

    private readonly IProfileService _service = Substitute.For<IProfileService>();
    private readonly ProfileClient _profileClient;

    public TestProfileClient()
    {
        AnswerWithContent(new ProfileContent());
        _service.GetProfile(default, default).ReturnsForAnyArgs(new PlayerProfileCard());
        _service.UploadPhoto(default, default).ReturnsForAnyArgs(string.Empty);
        _service.GetPhoto(default, default).ReturnsForAnyArgs([]);
        var channel = new FakeServiceChannel<IProfileService>(_service);
        _profileClient = new ProfileClient(channel);
    }

    public static TheoryData<ProfileRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<ProfileRejectionReason>();

    public static TheoryData<HeadToHeadResult> HeadToHeadResults => EnumTheoryData.ListAllValues<HeadToHeadResult>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void SaveProfile_RejectedFault_ThrowsSameRejection(ProfileRejectionReason reason)
    {
        var fault = new ProfileRejectedFault { Reason = reason };
        _service.SaveProfile(default, default).ThrowsForAnyArgs(new FaultException<ProfileRejectedFault>(fault));
        Action saveProfile = () => _profileClient.SaveProfile(SessionToken, _profileWithoutLinks);

        Exception? exception = Record.Exception(saveProfile);

        var rejected = exception as ProfileRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void SaveProfile_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new ProfileRejectedFault { Reason = UnknownReason };
        _service.SaveProfile(default, default).ThrowsForAnyArgs(new FaultException<ProfileRejectedFault>(fault));

        Action saveProfile = () => _profileClient.SaveProfile(SessionToken, _profileWithoutLinks);

        Assert.Throws<ArgumentOutOfRangeException>(saveProfile);
    }

    [Fact]
    public void SaveProfile_LinkFault_KeepsRejectedPositions()
    {
        var fault = new ProfileRejectedFault
        {
            Reason = ProfileRejectionReason.InvalidLinks,
            RejectedLinkPositions = [RejectedLinkPosition],
        };
        _service.SaveProfile(default, default).ThrowsForAnyArgs(new FaultException<ProfileRejectedFault>(fault));
        Action saveProfile = () => _profileClient.SaveProfile(SessionToken, _profileWithoutLinks);
        IReadOnlyList<int> expectedPositions = [RejectedLinkPosition];

        Exception? exception = Record.Exception(saveProfile);

        var rejected = exception as ProfileRejectedException;
        Assert.Equal(expectedPositions, rejected?.RejectedLinkPositions);
    }

    [Fact]
    public void SaveProfile_FaultWithoutPositions_HasNoRejectedPositions()
    {
        var fault = new ProfileRejectedFault { Reason = ProfileRejectionReason.TooManyLinks };
        _service.SaveProfile(default, default).ThrowsForAnyArgs(new FaultException<ProfileRejectedFault>(fault));
        Action saveProfile = () => _profileClient.SaveProfile(SessionToken, _profileWithoutLinks);

        Exception? exception = Record.Exception(saveProfile);

        var rejected = exception as ProfileRejectedException;
        Assert.Equal(0, rejected?.RejectedLinkPositions.Count);
    }

    [Fact]
    public void SaveProfile_NullSessionToken_ThrowsArgumentNullException()
    {
        Action saveProfile = () => _profileClient.SaveProfile(null!, _profileWithoutLinks);

        Assert.Throws<ArgumentNullException>("sessionToken", saveProfile);
    }

    [Fact]
    public void SaveProfile_NullProfile_ThrowsArgumentNullException()
    {
        Action saveProfile = () => _profileClient.SaveProfile(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("profile", saveProfile);
    }

    [Fact]
    public void SaveProfile_AnyProfile_SendsTokenAndIcon()
    {
        _profileClient.SaveProfile(SessionToken, new EditableProfile(IconId, _links));

        _service.Received(1).SaveProfile(SessionToken, Arg.Is<ProfileContent>(content => content.IconId == IconId));
    }

    [Fact]
    public void SaveProfile_AnyProfile_SendsTheLinks()
    {
        _profileClient.SaveProfile(SessionToken, new EditableProfile(IconId, _links));

        _service.Received(1).SaveProfile(
            Arg.Any<string>(),
            Arg.Is<ProfileContent>(content => content.Links != null && content.Links.SequenceEqual(_links)));
    }

    [Fact]
    public void SaveProfile_ServerContent_ReturnsSavedIcon()
    {
        AnswerWithContent(new ProfileContent { IconId = SavedIconId });

        EditableProfile savedProfile = _profileClient.SaveProfile(SessionToken, _profileWithoutLinks);

        Assert.Equal(SavedIconId, savedProfile.IconId);
    }

    [Fact]
    public void GetEditableProfile_NullSessionToken_ThrowsArgumentNullException()
    {
        Action getEditableProfile = () => _profileClient.GetEditableProfile(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", getEditableProfile);
    }

    [Fact]
    public void GetEditableProfile_AnyToken_SendsTheSessionToken()
    {
        _profileClient.GetEditableProfile(SessionToken);

        _service.Received(1).GetEditableProfile(SessionToken);
    }

    [Fact]
    public void GetEditableProfile_ServerContent_KeepsIconAndPhoto()
    {
        AnswerWithContent(CreateContent());

        EditableProfile profile = _profileClient.GetEditableProfile(SessionToken);

        Assert.Equal((IconId, PhotoId), (profile.IconId, profile.PhotoId));
    }

    [Fact]
    public void GetEditableProfile_ServerContent_KeepsTheLinks()
    {
        AnswerWithContent(CreateContent());

        EditableProfile profile = _profileClient.GetEditableProfile(SessionToken);

        Assert.Equal(_links, profile.Links);
    }

    [Fact]
    public void GetEditableProfile_ContentWithoutValues_UsesEmptyValues()
    {
        AnswerWithContent(new ProfileContent());

        EditableProfile profile = _profileClient.GetEditableProfile(SessionToken);

        Assert.Equal((0, string.Empty), (profile.Links.Count, profile.PhotoId));
    }

    [Fact]
    public void GetEditableProfile_UntypedFault_ThrowsServerErrorException()
    {
        _service.GetEditableProfile(default).ThrowsForAnyArgs(new FaultException());

        Action getEditableProfile = () => _profileClient.GetEditableProfile(SessionToken);

        Assert.Throws<ServerErrorException>(getEditableProfile);
    }

    [Fact]
    public void GetEditableProfile_LostConnection_ThrowsConnectionLostException()
    {
        _service.GetEditableProfile(default).ThrowsForAnyArgs(new CommunicationException());

        Action getEditableProfile = () => _profileClient.GetEditableProfile(SessionToken);

        Assert.Throws<ConnectionLostException>(getEditableProfile);
    }

    [Fact]
    public void GetEditableProfile_TimedOut_ThrowsConnectionLostException()
    {
        _service.GetEditableProfile(default).ThrowsForAnyArgs(new TimeoutException());

        Action getEditableProfile = () => _profileClient.GetEditableProfile(SessionToken);

        Assert.Throws<ConnectionLostException>(getEditableProfile);
    }

    [Fact]
    public void GetProfile_NullSessionToken_ThrowsArgumentNullException()
    {
        Action getProfile = () => _profileClient.GetProfile(null!, Nickname);

        Assert.Throws<ArgumentNullException>("sessionToken", getProfile);
    }

    [Fact]
    public void GetProfile_NullNickname_ThrowsArgumentNullException()
    {
        Action getProfile = () => _profileClient.GetProfile(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("nickname", getProfile);
    }

    [Fact]
    public void GetProfile_AnyNickname_SendsTokenAndNickname()
    {
        _profileClient.GetProfile(SessionToken, Nickname);

        _service.Received(1).GetProfile(SessionToken, Nickname);
    }

    [Fact]
    public void GetProfile_ServerCard_KeepsTheOwner()
    {
        _service.GetProfile(default, default).ReturnsForAnyArgs(CreateCard());
        var expectedOwner = new ProfileOwner(Nickname, IconId, isGuest: false)
        {
            PhotoId = PhotoId,
            FriendCode = FriendCode,
        };

        PlayerProfile profile = _profileClient.GetProfile(SessionToken, Nickname);

        Assert.Equal(expectedOwner, profile.Owner);
    }

    [Fact]
    public void GetProfile_GuestCardWithoutTexts_UsesEmptyTexts()
    {
        _service.GetProfile(default, default)
            .ReturnsForAnyArgs(new PlayerProfileCard { IconId = IconId, IsGuest = true });
        var expectedOwner = new ProfileOwner(string.Empty, IconId, isGuest: true);

        PlayerProfile profile = _profileClient.GetProfile(SessionToken, Nickname);

        Assert.Equal(expectedOwner, profile.Owner);
    }

    [Fact]
    public void GetProfile_ServerCard_KeepsTheLinks()
    {
        _service.GetProfile(default, default).ReturnsForAnyArgs(CreateCard());

        PlayerProfile profile = _profileClient.GetProfile(SessionToken, Nickname);

        Assert.Equal(_links, profile.Showcase.Links);
    }

    [Fact]
    public void GetProfile_ServerCard_KeepsTheModeRecord()
    {
        _service.GetProfile(default, default).ReturnsForAnyArgs(CreateCard());
        var expectedRecord = new ModeRecord(RankingGameMode.Quick, EloRating, new MatchTally(MatchesPlayed, MatchesWon));

        PlayerProfile profile = _profileClient.GetProfile(SessionToken, Nickname);

        Assert.Equal(expectedRecord, profile.Showcase.ModeRecords[0]);
    }

    [Fact]
    public void GetProfile_FriendCard_KeepsTheRelationship()
    {
        _service.GetProfile(default, default).ReturnsForAnyArgs(CreateCard());

        PlayerProfile profile = _profileClient.GetProfile(SessionToken, Nickname);

        Assert.Equal(FriendRelationship.AlreadyFriends, profile.Relationship);
    }

    [Fact]
    public void GetProfile_ServerCard_KeepsTheScore()
    {
        _service.GetProfile(default, default).ReturnsForAnyArgs(CreateCard());

        PlayerProfile profile = _profileClient.GetProfile(SessionToken, Nickname);

        Assert.Equal(new HeadToHead(ViewerWins, ShownPlayerWins, Draws), profile.SharedRecord.Score);
    }

    [Fact]
    public void GetProfile_ServerCard_KeepsTheSharedMatch()
    {
        _service.GetProfile(default, default).ReturnsForAnyArgs(CreateCard());
        var expectedMatch = new SharedMatch(
            RankingGameMode.FourPlayers,
            EndedMatchReason.Resignation,
            _endedAt,
            SharedMatchResult.ShownPlayerWon);

        PlayerProfile profile = _profileClient.GetProfile(SessionToken, Nickname);

        Assert.Equal(expectedMatch, profile.SharedRecord.RecentMatches[0]);
    }

    [Theory]
    [MemberData(nameof(HeadToHeadResults))]
    public void GetProfile_AnySharedResult_KeepsSameResult(HeadToHeadResult result)
    {
        PlayerProfileCard card = CreateCard();
        card.SharedMatches![0].Result = result;
        _service.GetProfile(default, default).ReturnsForAnyArgs(card);

        PlayerProfile profile = _profileClient.GetProfile(SessionToken, Nickname);

        Assert.Equal(result.ToString(), profile.SharedRecord.RecentMatches[0].Result.ToString());
    }

    [Fact]
    public void GetProfile_UnknownSharedResult_ThrowsArgumentOutOfRangeException()
    {
        PlayerProfileCard card = CreateCard();
        card.SharedMatches![0].Result = UnknownResult;
        _service.GetProfile(default, default).ReturnsForAnyArgs(card);

        Action getProfile = () => _profileClient.GetProfile(SessionToken, Nickname);

        Assert.Throws<ArgumentOutOfRangeException>(getProfile);
    }

    [Fact]
    public void GetProfile_CardWithoutLists_HasEmptyLists()
    {
        _service.GetProfile(default, default).ReturnsForAnyArgs(new PlayerProfileCard());

        PlayerProfile profile = _profileClient.GetProfile(SessionToken, Nickname);

        Assert.Equal((0, 0, 0), SummarizeListCounts(profile));
    }

    [Fact]
    public void UploadPhoto_NullSessionToken_ThrowsArgumentNullException()
    {
        Action uploadPhoto = () => _profileClient.UploadPhoto(null!, _photo);

        Assert.Throws<ArgumentNullException>("sessionToken", uploadPhoto);
    }

    [Fact]
    public void UploadPhoto_NullPhoto_ThrowsArgumentNullException()
    {
        Action uploadPhoto = () => _profileClient.UploadPhoto(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("photo", uploadPhoto);
    }

    [Fact]
    public void UploadPhoto_AnyPhoto_SendsTheSessionToken()
    {
        _profileClient.UploadPhoto(SessionToken, _photo);

        _service.Received(1).UploadPhoto(SessionToken, Arg.Any<byte[]>());
    }

    [Fact]
    public void UploadPhoto_AnyPhoto_SendsThePhoto()
    {
        _profileClient.UploadPhoto(SessionToken, _photo);

        _service.Received(1).UploadPhoto(Arg.Any<string>(), _photo);
    }

    [Fact]
    public void UploadPhoto_StoredPhoto_ReturnsThePhotoId()
    {
        _service.UploadPhoto(default, default).ReturnsForAnyArgs(PhotoId);

        string photoId = _profileClient.UploadPhoto(SessionToken, _photo);

        Assert.Equal(PhotoId, photoId);
    }

    [Fact]
    public void RemovePhoto_NullSessionToken_ThrowsArgumentNullException()
    {
        Action removePhoto = () => _profileClient.RemovePhoto(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", removePhoto);
    }

    [Fact]
    public void RemovePhoto_AnyToken_SendsTheSessionToken()
    {
        _profileClient.RemovePhoto(SessionToken);

        _service.Received(1).RemovePhoto(SessionToken);
    }

    [Fact]
    public void GetPhoto_NullSessionToken_ThrowsArgumentNullException()
    {
        Action getPhoto = () => _profileClient.GetPhoto(null!, Nickname);

        Assert.Throws<ArgumentNullException>("sessionToken", getPhoto);
    }

    [Fact]
    public void GetPhoto_NullNickname_ThrowsArgumentNullException()
    {
        Action getPhoto = () => _profileClient.GetPhoto(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("nickname", getPhoto);
    }

    [Fact]
    public void GetPhoto_AnyNickname_SendsTokenAndNickname()
    {
        _profileClient.GetPhoto(SessionToken, Nickname);

        _service.Received(1).GetPhoto(SessionToken, Nickname);
    }

    [Fact]
    public void GetPhoto_StoredPhoto_ReturnsThePhoto()
    {
        _service.GetPhoto(default, default).ReturnsForAnyArgs(_photo);

        byte[] photo = _profileClient.GetPhoto(SessionToken, Nickname);

        Assert.Same(_photo, photo);
    }

    private static ProfileContent CreateContent()
    {
        var content = new ProfileContent
        {
            IconId = IconId,
            Links = _links,
            PhotoId = PhotoId,
        };
        return content;
    }

    private static PlayerProfileCard CreateCard()
    {
        var modeRecord = new ProfileModeRecord
        {
            GameMode = LeaderboardGameMode.Quick,
            EloRating = EloRating,
            MatchesPlayed = MatchesPlayed,
            MatchesWon = MatchesWon,
        };
        var sharedMatch = new SharedMatchEntry
        {
            GameMode = LeaderboardGameMode.FourPlayers,
            EndReason = MatchEndReason.Resignation,
            EndedAt = _endedAt,
            Result = HeadToHeadResult.ShownPlayerWon,
        };
        var card = new PlayerProfileCard
        {
            Nickname = Nickname,
            IconId = IconId,
            PhotoId = PhotoId,
            FriendCode = FriendCode,
            Links = _links,
            ModeRecords = [modeRecord],
            Relationship = PlayerRelationship.Friends,
            ViewerWins = ViewerWins,
            ShownPlayerWins = ShownPlayerWins,
            Draws = Draws,
            SharedMatches = [sharedMatch],
        };
        return card;
    }

    private static (int, int, int) SummarizeListCounts(PlayerProfile profile)
    {
        int linkCount = profile.Showcase.Links.Count;
        int modeRecordCount = profile.Showcase.ModeRecords.Count;
        return (linkCount, modeRecordCount, profile.SharedRecord.RecentMatches.Count);
    }

    private void AnswerWithContent(ProfileContent content)
    {
        _service.GetEditableProfile(default).ReturnsForAnyArgs(content);
        _service.SaveProfile(default, default).ReturnsForAnyArgs(content);
    }
}
