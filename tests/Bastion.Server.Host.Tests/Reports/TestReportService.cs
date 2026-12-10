using System;
using Bastion.Contracts.Reports;
using Bastion.Contracts.Sessions;
using Bastion.Domain.Common;
using Bastion.Domain.Moderation;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Moderation;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Reports;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Bastion.Server.Host.Tests.Reports;

public sealed class TestReportService
{
    private const string SessionToken = "open-session-token";
    private const string CallerAddressOutsideCall = "0.0.0.0";
    private const string ReportedNickname = "pedro_rocas";
    private const string Description = "Insulted me after the match.";
    private const string ClosureIncidentId = "closure-incident";
    private const int MatchId = 41;
    private const int SanctionedAccountId = 11;
    private const int RemainingWaitMinutes = 7;
    private const int NoCalls = 0;
    private const PlayerReportReason UnknownContractReason = (PlayerReportReason)99;
    private const ReportRejection UnknownRejection = (ReportRejection)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _sanctionEnd = new(2026, 12, 12, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new(CallerAddressOutsideCall, string.Empty, string.Empty);
    private static readonly SessionAttempt _sessionAttempt = new(SessionToken, _connection, _now);
    private static readonly PlayerReportForm _form = new()
    {
        ReportedNickname = ReportedNickname,
        Reason = PlayerReportReason.Harassment,
        Description = Description,
        MatchId = MatchId,
        IsFromRoom = true,
    };

    private readonly FakePlayerReportService _playerReportService = new();
    private readonly FakeMatchAbandonmentService _matchAbandonmentService = new();
    private readonly FakeRoomKeeper _roomKeeper = new();
    private readonly FakeMatchmakingPool _matchmakingPool = new();
    private readonly FakeSanctionNotifier _sanctionNotifier = new();
    private readonly ReportService _reportService;

    public TestReportService()
    {
        var clock = new FixedTimeProvider(_now);
        _reportService = new ReportService(
            _playerReportService,
            _matchAbandonmentService,
            _roomKeeper,
            _matchmakingPool,
            _sanctionNotifier,
            clock);
    }

    public static TheoryData<PlayerReportReason, ReportReason> Reasons => new()
    {
        { PlayerReportReason.OffensiveLanguage, ReportReason.OffensiveLanguage },
        { PlayerReportReason.Harassment, ReportReason.Harassment },
        { PlayerReportReason.InappropriateName, ReportReason.InappropriateName },
        { PlayerReportReason.Cheating, ReportReason.Cheating },
        { PlayerReportReason.UnsportsmanlikeConduct, ReportReason.UnsportsmanlikeConduct },
    };

    public static TheoryData<ReportRejection, ReportRejectionReason> Rejections => new()
    {
        { ReportRejection.InvalidTarget, ReportRejectionReason.InvalidTarget },
        { ReportRejection.InvalidReason, ReportRejectionReason.InvalidReason },
        { ReportRejection.InvalidDescription, ReportRejectionReason.InvalidDescription },
        { ReportRejection.Duplicate, ReportRejectionReason.Duplicate },
        { ReportRejection.Throttled, ReportRejectionReason.Throttled },
    };

    [Fact]
    public void ReportPlayer_Form_AsksWithCallerSessionAttempt()
    {
        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(_sessionAttempt, _playerReportService.ReceivedAttempt);
    }

    [Fact]
    public void ReportPlayer_Form_AsksWithSameReport()
    {
        var expectedReport = new PlayerReport
        {
            ReportedNickname = ReportedNickname,
            Reason = ReportReason.Harassment,
            Description = Description,
            MatchId = MatchId,
            IsFromRoom = true,
        };

        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(expectedReport, _playerReportService.ReceivedReport);
    }

    [Fact]
    public void ReportPlayer_NullDescription_AsksWithEmptyDescription()
    {
        var form = new PlayerReportForm { ReportedNickname = ReportedNickname };

        _reportService.ReportPlayer(SessionToken, form);

        Assert.Equal(string.Empty, _playerReportService.ReceivedReport.Description);
    }

    [Theory]
    [MemberData(nameof(Reasons))]
    public void ReportPlayer_Reason_AsksWithSameReason(PlayerReportReason reason, ReportReason expectedReason)
    {
        var form = new PlayerReportForm { ReportedNickname = ReportedNickname, Reason = reason };

        _reportService.ReportPlayer(SessionToken, form);

        Assert.Equal(expectedReason, _playerReportService.ReceivedReport.Reason);
    }

    [Fact]
    public void ReportPlayer_UnknownReason_AsksWithUndefinedReason()
    {
        var form = new PlayerReportForm { ReportedNickname = ReportedNickname, Reason = UnknownContractReason };

        _reportService.ReportPlayer(SessionToken, form);

        Assert.False(Enum.IsDefined(_playerReportService.ReceivedReport.Reason));
    }

    [Fact]
    public void ReportPlayer_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action reportPlayer = () => _reportService.ReportPlayer(null, _form);

        Assert.Throws<FaultException<InvalidSessionFault>>(reportPlayer);
    }

    [Fact]
    public void ReportPlayer_NullForm_ThrowsInvalidTargetRejection()
    {
        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, null);

        Assert.Equal(ReportRejectionReason.InvalidTarget, RecordRejectionReason(reportPlayer));
    }

    [Fact]
    public void ReportPlayer_NullNickname_ThrowsInvalidTargetRejection()
    {
        var form = new PlayerReportForm { Reason = PlayerReportReason.Cheating };

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, form);

        Assert.Equal(ReportRejectionReason.InvalidTarget, RecordRejectionReason(reportPlayer));
    }

    [Fact]
    public void ReportPlayer_InvalidSession_ThrowsInvalidSessionFault()
    {
        _playerReportService.Failure = new InvalidSessionException();

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Throws<FaultException<InvalidSessionFault>>(reportPlayer);
    }

    [Fact]
    public void ReportPlayer_GuestAccount_ThrowsGuestAccountRejection()
    {
        _playerReportService.Failure = new GuestAccountException();

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(ReportRejectionReason.GuestAccount, RecordRejectionReason(reportPlayer));
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void ReportPlayer_Rejected_ThrowsSameReason(ReportRejection rejection, ReportRejectionReason expectedReason)
    {
        _playerReportService.Failure = new ReportRejectedException(rejection);

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(expectedReason, RecordRejectionReason(reportPlayer));
    }

    [Fact]
    public void ReportPlayer_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _playerReportService.Failure = new ReportRejectedException(UnknownRejection);

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Throws<ArgumentOutOfRangeException>(reportPlayer);
    }

    [Fact]
    public void ReportPlayer_Throttled_ThrowsSameRemainingWait()
    {
        _playerReportService.Failure = new ReportRejectedException(ReportRejection.Throttled, RemainingWaitMinutes);

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(RemainingWaitMinutes, RecordRemainingWaitMinutes(reportPlayer));
    }

    [Fact]
    public void ReportPlayer_SaveFailure_ThrowsUntypedFault()
    {
        _playerReportService.Failure = new DbUpdateException();

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Throws<FaultException>(reportPlayer);
    }

    [Fact]
    public void ReportPlayer_DatabaseFailure_ThrowsUntypedFault()
    {
        _playerReportService.Failure = new FakeDbException();

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Throws<FaultException>(reportPlayer);
    }

    [Fact]
    public void ReportPlayer_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _playerReportService.Failure = new FakeDbException();
        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Exception? exception = Record.Exception(reportPlayer);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }

    [Fact]
    public void ReportPlayer_NoSanction_NotifiesNoOne()
    {
        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(NoCalls, _sanctionNotifier.CallCount);
    }

    [Fact]
    public void ReportPlayer_NoSanction_LeavesMatchSearchAlone()
    {
        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(NoCalls, _matchmakingPool.RemoveCallCount);
    }

    [Fact]
    public void ReportPlayer_ChatSanction_NotifiesSameSanction()
    {
        Sanction sanction = UseSanction(SanctionScope.Chat);

        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Same(sanction, _sanctionNotifier.ReceivedSanction);
    }

    [Fact]
    public void ReportPlayer_ChatSanction_KeepsPlayerInRoom()
    {
        UseSanction(SanctionScope.Chat);

        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(NoCalls, _roomKeeper.LeaveCallCount);
    }

    [Fact]
    public void ReportPlayer_ChatSanction_KeepsPlayerInMatch()
    {
        UseSanction(SanctionScope.Chat);

        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(NoCalls, _matchAbandonmentService.SanctionCallCount);
    }

    [Fact]
    public void ReportPlayer_AccountSanction_NotifiesSameSanction()
    {
        Sanction sanction = UseSanction(SanctionScope.Account);

        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Same(sanction, _sanctionNotifier.ReceivedSanction);
    }

    [Fact]
    public void ReportPlayer_AccountSanction_EndsMatchSearchOfSanctionedAccount()
    {
        UseSanction(SanctionScope.Account);

        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(SanctionedAccountId, _matchmakingPool.ReceivedRemovedAccountId);
    }

    [Fact]
    public void ReportPlayer_AccountSanction_TakesSanctionedAccountOutOfRoom()
    {
        UseSanction(SanctionScope.Account);

        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal((SanctionedAccountId, _now), (_roomKeeper.ReceivedLeavingAccountId, _roomKeeper.ReceivedNow));
    }

    [Fact]
    public void ReportPlayer_AccountSanctionWhileSearching_TakesSanctionedAccountOutOfRoom()
    {
        UseSanction(SanctionScope.Account);
        _matchmakingPool.RemovedAnswer = true;

        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(SanctionedAccountId, _roomKeeper.ReceivedLeavingAccountId);
    }

    [Fact]
    public void ReportPlayer_AccountSanction_AbandonsMatchOfSanctionedAccount()
    {
        UseSanction(SanctionScope.Account);

        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal((SanctionedAccountId, _now), SummarizeAbandonment());
    }

    [Fact]
    public void ReportPlayer_RoomSaveFailure_ThrowsNothing()
    {
        UseSanction(SanctionScope.Account);
        _roomKeeper.Failure = new DbUpdateException();

        Exception? exception = Record.Exception(() => _reportService.ReportPlayer(SessionToken, _form));

        Assert.Null(exception);
    }

    [Fact]
    public void ReportPlayer_RoomDatabaseFailure_ThrowsNothing()
    {
        UseSanction(SanctionScope.Account);
        _roomKeeper.Failure = new FakeDbException();

        Exception? exception = Record.Exception(() => _reportService.ReportPlayer(SessionToken, _form));

        Assert.Null(exception);
    }

    [Fact]
    public void ReportPlayer_RoomDatabaseFailure_StillAbandonsMatch()
    {
        UseSanction(SanctionScope.Account);
        _roomKeeper.Failure = new FakeDbException();

        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(SanctionedAccountId, _matchAbandonmentService.ReceivedAccountId);
    }

    [Fact]
    public void ReportPlayer_MatchClosurePending_ThrowsNothing()
    {
        UseSanction(SanctionScope.Account);
        _matchAbandonmentService.Failure = new MatchClosurePendingException(ClosureIncidentId);

        Exception? exception = Record.Exception(() => _reportService.ReportPlayer(SessionToken, _form));

        Assert.Null(exception);
    }

    [Fact]
    public void ReportPlayer_MatchRepositoryFailure_ThrowsNothing()
    {
        UseSanction(SanctionScope.Account);
        _matchAbandonmentService.Failure = new MatchRepositoryException();

        Exception? exception = Record.Exception(() => _reportService.ReportPlayer(SessionToken, _form));

        Assert.Null(exception);
    }

    [Fact]
    public void ReportPlayer_MatchRepositoryFailure_StillNotifiesSanction()
    {
        Sanction sanction = UseSanction(SanctionScope.Account);
        _matchAbandonmentService.Failure = new MatchRepositoryException();

        _reportService.ReportPlayer(SessionToken, _form);

        Assert.Same(sanction, _sanctionNotifier.ReceivedSanction);
    }

    private static ReportRejectionReason? RecordRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<ReportRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private static int? RecordRemainingWaitMinutes(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<ReportRejectedFault>;
        return rejection?.Detail.RemainingWaitMinutes;
    }

    private Sanction UseSanction(SanctionScope scope)
    {
        var sanction = new Sanction(SanctionedAccountId, scope, _sanctionEnd);
        _playerReportService.SanctionAnswer = Lookup.Found(sanction);
        return sanction;
    }

    private (int, DateTime) SummarizeAbandonment()
    {
        return (_matchAbandonmentService.ReceivedAccountId, _matchAbandonmentService.ReceivedNow);
    }
}
