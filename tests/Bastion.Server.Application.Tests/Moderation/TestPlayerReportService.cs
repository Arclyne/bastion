using System;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Moderation;
using Bastion.Domain.Rooms;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Moderation;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Accounts;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Moderation;

public sealed class TestPlayerReportService
{
    private const string ReporterToken = "token-reporter";
    private const string SecondReporterToken = "token-second";
    private const string ThirdReporterToken = "token-third";
    private const string ReportedNickname = "kobo";
    private const string ReportedEmail = "kobo@correo.mx";
    private const string UnknownNickname = "nadie";
    private const int ReporterId = 11;
    private const int SecondReporterId = 12;
    private const int ThirdReporterId = 13;
    private const int ReportedId = 0;
    private const int SharedMatchId = 40;
    private const int OtherMatchId = 41;
    private const int RoomId = 7;
    private const string RoomCode = "K7P2QX";
    private const int PrivateRoomClockMinutes = 5;
    private const int MinutesBetweenReports = 10;
    private const int ExpiredSessionAgeDays = 2;
    private const string Description = "Me insultó en el chat.";
    private const ReportReason UndefinedReason = (ReportReason)99;

    private static readonly DateTime _now = new(2026, 11, 30, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly RoomRegistry _roomRegistry = new(new FakeRoomCodeGenerator());
    private readonly PlayerReportService _reportService;
    private readonly Account _reported;

    public TestPlayerReportService()
    {
        var roomRepository = new FakeRoomRepository();
        var matchCreator = new PrivateMatchCreator(new FakeMatchRepository(), roomRepository, new FakeTurnOrderShuffler());
        var roomKeeper = new RoomKeeper(
            _roomRegistry,
            roomRepository,
            new FakeRoomNotifier(),
            matchCreator,
            new FakeMatchmakingNotifier(),
            new MatchmakingPool());
        _reportService = new PlayerReportService(_unitOfWork, _sessionVerifier, roomKeeper);
        _reported = AccountSampleFactory.CreatePending(ReportedNickname, ReportedEmail);
        _reported.Activate();
        _unitOfWork.AccountRepository.AddAccount(_reported);
        _sessionVerifier.Add(ReporterToken, new ConnectedPlayer(ReporterId, "luis_quo"));
        _sessionVerifier.Add(SecondReporterToken, new ConnectedPlayer(SecondReporterId, "ana_muro"));
        _sessionVerifier.Add(ThirdReporterToken, new ConnectedPlayer(ThirdReporterId, "rayo"));
    }

    [Fact]
    public void ReportPlayer_GuestReporter_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(ReporterToken);
        Action report = () => Report(ReporterToken, CreateReport());

        Assert.Throws<GuestAccountException>(report);
    }

    [Fact]
    public void ReportPlayer_UnknownNickname_RejectsInvalidTarget()
    {
        PlayerReport report = CreateReport() with { ReportedNickname = UnknownNickname };

        ReportRejection rejection = RecordRejection(ReporterToken, report);

        Assert.Equal(ReportRejection.InvalidTarget, rejection);
    }

    [Fact]
    public void ReportPlayer_Themselves_RejectsInvalidTarget()
    {
        _sessionVerifier.Add(ReporterToken, new ConnectedPlayer(ReportedId, ReportedNickname));

        ReportRejection rejection = RecordRejection(ReporterToken, CreateReport());

        Assert.Equal(ReportRejection.InvalidTarget, rejection);
    }

    [Fact]
    public void ReportPlayer_UndefinedReason_RejectsInvalidReason()
    {
        PlayerReport report = CreateReport() with { Reason = UndefinedReason };

        ReportRejection rejection = RecordRejection(ReporterToken, report);

        Assert.Equal(ReportRejection.InvalidReason, rejection);
    }

    [Fact]
    public void ReportPlayer_TooLongDescription_RejectsInvalidDescription()
    {
        string longDescription = new('a', ReportPolicy.MaximumDescriptionLength + 1);
        PlayerReport report = CreateReport() with { Description = longDescription };

        ReportRejection rejection = RecordRejection(ReporterToken, report);

        Assert.Equal(ReportRejection.InvalidDescription, rejection);
    }

    [Fact]
    public void ReportPlayer_MatchNotShared_RejectsInvalidTarget()
    {
        _unitOfWork.ReportRepository.AddParticipation(OtherMatchId, ReporterId);
        PlayerReport report = CreateReport() with { MatchId = OtherMatchId };

        ReportRejection rejection = RecordRejection(ReporterToken, report);

        Assert.Equal(ReportRejection.InvalidTarget, rejection);
    }

    [Fact]
    public void ReportPlayer_SharedMatch_AttachesTheMatch()
    {
        AddSharedMatch(ReporterId);
        PlayerReport report = CreateReport() with { MatchId = SharedMatchId };

        Report(ReporterToken, report);

        Report savedReport = _unitOfWork.ReportRepository.Reports.Single();
        Assert.Equal(SharedMatchId, savedReport.MatchId);
    }

    [Fact]
    public void ReportPlayer_SameMatchTwice_RejectsDuplicate()
    {
        AddSharedMatch(ReporterId);
        PlayerReport report = CreateReport() with { MatchId = SharedMatchId };
        Report(ReporterToken, report);

        ReportRejection rejection = RecordRejection(ReporterToken, report);

        Assert.Equal(ReportRejection.Duplicate, rejection);
    }

    [Fact]
    public void ReportPlayer_WithoutEvidenceTwiceInADay_RejectsDuplicate()
    {
        Report(ReporterToken, CreateReport());

        ReportRejection rejection = RecordRejection(ReporterToken, CreateReport());

        Assert.Equal(ReportRejection.Duplicate, rejection);
    }

    [Fact]
    public void ReportPlayer_FromRoomWithoutRoom_RejectsInvalidTarget()
    {
        PlayerReport report = CreateReport() with { IsFromRoom = true };

        ReportRejection rejection = RecordRejection(ReporterToken, report);

        Assert.Equal(ReportRejection.InvalidTarget, rejection);
    }

    [Fact]
    public void ReportPlayer_FromSharedRoom_AttachesTheRoom()
    {
        OpenSharedRoom();
        PlayerReport report = CreateReport() with { IsFromRoom = true };

        Report(ReporterToken, report);

        Report savedReport = _unitOfWork.ReportRepository.Reports.Single();
        Assert.Equal(RoomId, savedReport.RoomId);
    }

    [Fact]
    public void ReportPlayer_LimitReached_RejectsThrottled()
    {
        AddEarlierReports(ReportPolicy.MaximumReportsPerPeriod);
        PlayerReport report = CreateReport() with { MatchId = SharedMatchId };
        AddSharedMatch(ReporterId);

        ReportRejection rejection = RecordRejection(ReporterToken, report);

        Assert.Equal(ReportRejection.Throttled, rejection);
    }

    [Fact]
    public void ReportPlayer_FirstReport_LeavesItPending()
    {
        Report(ReporterToken, CreateReport());

        Report savedReport = _unitOfWork.ReportRepository.Reports.Single();
        Assert.Equal(ReportStatus.Pending, savedReport.Status);
    }

    [Fact]
    public void ReportPlayer_FirstReport_LeavesTheAccountActive()
    {
        Report(ReporterToken, CreateReport());

        Assert.Equal(AccountStatus.Active, _reported.AccountStatus);
    }

    [Fact]
    public void ReportPlayer_Always_LocksTheReportedAccount()
    {
        _unitOfWork.AccountRepository.LockForUpdate(ReporterId);

        Report(ReporterToken, CreateReport());

        Assert.Equal(ReportedId, _unitOfWork.AccountRepository.LockedAccountId);
    }

    [Fact]
    public void ReportPlayer_ThreeReportsFromOnePlayer_AppliesNoStrike()
    {
        AddEarlierReports(ReportPolicy.StrikeReporterCount - 1);

        Report(ReporterToken, CreateReport());

        Assert.Equal(0, _unitOfWork.SanctionRepository.CountReceived(ReportedId));
    }

    [Fact]
    public void ReportPlayer_ThirdReporter_RestrictsTheChat()
    {
        ReportFromThreePlayers();

        Sanction sanction = _unitOfWork.SanctionRepository.ListChatSanctions(ReportedId).Single();
        Assert.True(sanction.IsInEffectAt(_now));
    }

    [Fact]
    public void ReportPlayer_ThirdReporter_AttendsEveryPendingReport()
    {
        ReportFromThreePlayers();

        bool isAnyPending = _unitOfWork.ReportRepository.Reports.Any(report => report.Status == ReportStatus.Pending);
        Assert.False(isAnyPending);
    }

    [Fact]
    public void ReportPlayer_ThirdReporter_LogsTheSanction()
    {
        ReportFromThreePlayers();

        ModerationLogEntry entry = _unitOfWork.ModerationLogRepository.Entries.Single();
        Assert.Equal(ModerationAction.SanctionApplied, entry.Action);
    }

    [Fact]
    public void ReportPlayer_FirstStrike_ReturnsChatSanction()
    {
        Lookup<Sanction> appliedSanction = ReportFromThreePlayers();

        Assert.Equal(SanctionScope.Chat, appliedSanction.GetValue().Scope);
    }

    [Fact]
    public void ReportPlayer_FirstReport_ReturnsNoSanction()
    {
        Lookup<Sanction> appliedSanction = Report(ReporterToken, CreateReport());

        Assert.False(appliedSanction.IsFound);
    }

    [Fact]
    public void ReportPlayer_SecondStrike_SuspendsTheAccount()
    {
        AddEarlierSanction();

        ReportFromThreePlayers();

        Assert.Equal(AccountStatus.Suspended, _reported.AccountStatus);
    }

    [Fact]
    public void ReportPlayer_SecondStrike_ClosesTheOpenSessions()
    {
        AddEarlierSanction();
        Session session = AddOpenSession();

        ReportFromThreePlayers();

        Assert.Equal(SessionCloseReason.Sanction, session.CloseReason);
    }

    [Fact]
    public void ReportPlayer_SecondStrikeWithExpiredSession_LeavesItForTheExpiryReview()
    {
        AddEarlierSanction();
        Session expiredSession = AddSession(_now.AddDays(-ExpiredSessionAgeDays));

        ReportFromThreePlayers();

        Assert.Null(expiredSession.EndedAt);
    }

    [Fact]
    public void ReportPlayer_SecondStrike_ReturnsAccountSanction()
    {
        AddEarlierSanction();

        Lookup<Sanction> appliedSanction = ReportFromThreePlayers();

        Assert.Equal(SanctionScope.Account, appliedSanction.GetValue().Scope);
    }

    [Fact]
    public void ReportPlayer_ThirdStrike_BansTheAccount()
    {
        AddEarlierSanction();
        AddEarlierSanction();

        ReportFromThreePlayers();

        Assert.Equal(AccountStatus.Banned, _reported.AccountStatus);
    }

    [Fact]
    public void ReportPlayer_BannedPlayer_KeepsTheReportsPending()
    {
        var permanentSanction = new Sanction(ReportedId, SanctionScope.Account, null);
        _reported.ApplySanction(permanentSanction);

        ReportFromThreePlayers();

        bool isEveryPending = _unitOfWork.ReportRepository.Reports.All(report => report.Status == ReportStatus.Pending);
        Assert.True(isEveryPending);
    }

    private static PlayerReport CreateReport()
    {
        return new PlayerReport
        {
            ReportedNickname = ReportedNickname,
            Reason = ReportReason.OffensiveLanguage,
            Description = Description,
        };
    }

    private Lookup<Sanction> Report(string token, PlayerReport report)
    {
        var attempt = new SessionAttempt(token, _connection, _now);
        return _reportService.ReportPlayer(attempt, report);
    }

    private ReportRejection RecordRejection(string token, PlayerReport report)
    {
        Action reportPlayer = () => Report(token, report);
        ReportRejectedException rejection = Assert.Throws<ReportRejectedException>(reportPlayer);
        return rejection.Rejection;
    }

    private Lookup<Sanction> ReportFromThreePlayers()
    {
        Report(ReporterToken, CreateReport());
        Report(SecondReporterToken, CreateReport());
        return Report(ThirdReporterToken, CreateReport());
    }

    private void AddSharedMatch(int reporterId)
    {
        _unitOfWork.ReportRepository.AddParticipation(SharedMatchId, reporterId);
        _unitOfWork.ReportRepository.AddParticipation(SharedMatchId, ReportedId);
    }

    private void AddEarlierReports(int count)
    {
        for (int index = 1; index <= count; index++)
        {
            int matchId = SharedMatchId + index;
            var submission = new ReportSubmission
            {
                ReporterId = ReporterId,
                ReportedId = ReportedId,
                Reason = ReportReason.Harassment,
                MatchId = matchId,
            };
            DateTime submittedAt = _now.AddMinutes(-MinutesBetweenReports * index);
            _unitOfWork.ReportRepository.Add(new Report(submission, submittedAt));
        }
    }

    private void AddEarlierSanction()
    {
        DateTime ended = _now.AddDays(-1);
        _unitOfWork.SanctionRepository.Add(new Sanction(ReportedId, SanctionScope.Chat, ended));
    }

    private Session AddOpenSession()
    {
        return AddSession(_now.AddHours(-1));
    }

    private Session AddSession(DateTime startedAt)
    {
        var session = new Session(ReportedId, [1, 2, 3], startedAt, _connection);
        _unitOfWork.SessionRepository.Add(session);
        return session;
    }

    private void OpenSharedRoom()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        var settings = new RoomSettings(classicMode, classicMode.WallsPerPlayer, PrivateRoomClockMinutes);
        var identity = new RoomIdentity(RoomId, RoomCode);
        var room = new WaitingRoom(identity, settings, new RoomMember(ReporterId, "luis_quo"));
        _roomRegistry.TryOpen(room);
        _roomRegistry.Admit(RoomCode, new RoomMember(ReportedId, ReportedNickname), _now);
    }
}
