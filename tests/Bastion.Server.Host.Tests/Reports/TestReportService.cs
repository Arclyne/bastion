using System;
using Bastion.Contracts.Reports;
using Bastion.Contracts.Sessions;
using Bastion.Domain.Common;
using Bastion.Domain.Moderation;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Abandonment;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Moderation;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Reports;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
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

    private readonly IPlayerReportService _playerReportService = Substitute.For<IPlayerReportService>();
    private readonly IMatchAbandonmentService _matchAbandonmentService = Substitute.For<IMatchAbandonmentService>();
    private readonly IRoomKeeper _roomKeeper = Substitute.For<IRoomKeeper>();
    private readonly IMatchmakingPool _matchmakingPool = Substitute.For<IMatchmakingPool>();
    private readonly ISanctionNotifier _sanctionNotifier = Substitute.For<ISanctionNotifier>();
    private readonly ISessionChannelCloser _sessionChannelCloser = Substitute.For<ISessionChannelCloser>();
    private readonly ReportService _reportService;

    public TestReportService()
    {
        var noSanction = Lookup.Missing<Sanction>(nameof(Sanction));
        _playerReportService.ReportPlayer(default!, default!).ReturnsForAnyArgs(noSanction);
        var clock = new FixedTimeProvider(_now);
        _reportService = new ReportService(
            _playerReportService,
            _matchAbandonmentService,
            _roomKeeper,
            _matchmakingPool,
            _sanctionNotifier,
            _sessionChannelCloser,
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

        _playerReportService.Received(1).ReportPlayer(_sessionAttempt, Arg.Any<PlayerReport>());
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

        _playerReportService.Received(1).ReportPlayer(Arg.Any<SessionAttempt>(), expectedReport);
    }

    [Fact]
    public void ReportPlayer_NullDescription_AsksWithEmptyDescription()
    {
        var form = new PlayerReportForm { ReportedNickname = ReportedNickname };

        _reportService.ReportPlayer(SessionToken, form);

        _playerReportService.Received(1).ReportPlayer(
            Arg.Any<SessionAttempt>(),
            Arg.Is<PlayerReport>(report => report.Description == string.Empty));
    }

    [Theory]
    [MemberData(nameof(Reasons))]
    public void ReportPlayer_Reason_AsksWithSameReason(PlayerReportReason reason, ReportReason expectedReason)
    {
        var form = new PlayerReportForm { ReportedNickname = ReportedNickname, Reason = reason };

        _reportService.ReportPlayer(SessionToken, form);

        _playerReportService.Received(1).ReportPlayer(
            Arg.Any<SessionAttempt>(),
            Arg.Is<PlayerReport>(report => report.Reason == expectedReason));
    }

    [Fact]
    public void ReportPlayer_UnknownReason_AsksWithUndefinedReason()
    {
        var form = new PlayerReportForm { ReportedNickname = ReportedNickname, Reason = UnknownContractReason };

        _reportService.ReportPlayer(SessionToken, form);

        _playerReportService.Received(1).ReportPlayer(
            Arg.Any<SessionAttempt>(),
            Arg.Is<PlayerReport>(report => !Enum.IsDefined(report.Reason)));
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
        _playerReportService.ReportPlayer(default!, default!).ThrowsForAnyArgs(new InvalidSessionException());

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Throws<FaultException<InvalidSessionFault>>(reportPlayer);
    }

    [Fact]
    public void ReportPlayer_GuestAccount_ThrowsGuestAccountRejection()
    {
        _playerReportService.ReportPlayer(default!, default!).ThrowsForAnyArgs(new GuestAccountException());

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(ReportRejectionReason.GuestAccount, RecordRejectionReason(reportPlayer));
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void ReportPlayer_Rejected_ThrowsSameReason(ReportRejection rejection, ReportRejectionReason expectedReason)
    {
        _playerReportService.ReportPlayer(default!, default!).ThrowsForAnyArgs(new ReportRejectedException(rejection));

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(expectedReason, RecordRejectionReason(reportPlayer));
    }

    [Fact]
    public void ReportPlayer_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _playerReportService.ReportPlayer(default!, default!)
            .ThrowsForAnyArgs(new ReportRejectedException(UnknownRejection));

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Throws<ArgumentOutOfRangeException>(reportPlayer);
    }

    [Fact]
    public void ReportPlayer_Throttled_ThrowsSameRemainingWait()
    {
        _playerReportService.ReportPlayer(default!, default!)
            .ThrowsForAnyArgs(new ReportRejectedException(ReportRejection.Throttled, RemainingWaitMinutes));

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Equal(RemainingWaitMinutes, RecordRemainingWaitMinutes(reportPlayer));
    }

    [Fact]
    public void ReportPlayer_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _playerReportService.ReportPlayer(default!, default!).ThrowsForAnyArgs(new FakeDbException());

        Action reportPlayer = () => _reportService.ReportPlayer(SessionToken, _form);

        Assert.Throws<FakeDbException>(reportPlayer);
    }

    [Fact]
    public void ReportPlayer_NoSanction_NotifiesNoOne()
    {
        _reportService.ReportPlayer(SessionToken, _form);

        _sanctionNotifier.DidNotReceiveWithAnyArgs().NotifySanctionApplied(default!);
    }

    [Fact]
    public void ReportPlayer_NoSanction_LeavesMatchSearchAlone()
    {
        _reportService.ReportPlayer(SessionToken, _form);

        _matchmakingPool.DidNotReceiveWithAnyArgs().TryRemove(default);
    }

    [Fact]
    public void ReportPlayer_ChatSanction_NotifiesSameSanction()
    {
        Sanction sanction = UseSanction(SanctionScope.Chat);

        _reportService.ReportPlayer(SessionToken, _form);

        _sanctionNotifier.Received(1).NotifySanctionApplied(sanction);
    }

    [Fact]
    public void ReportPlayer_ChatSanction_KeepsPlayerInRoom()
    {
        UseSanction(SanctionScope.Chat);

        _reportService.ReportPlayer(SessionToken, _form);

        _roomKeeper.DidNotReceiveWithAnyArgs().Leave(default, default);
    }

    [Fact]
    public void ReportPlayer_ChatSanction_KeepsPlayerInMatch()
    {
        UseSanction(SanctionScope.Chat);

        _reportService.ReportPlayer(SessionToken, _form);

        _matchAbandonmentService.DidNotReceiveWithAnyArgs().AbandonForSanction(default, default);
    }

    [Fact]
    public void ReportPlayer_AccountSanction_NotifiesSameSanction()
    {
        Sanction sanction = UseSanction(SanctionScope.Account);

        _reportService.ReportPlayer(SessionToken, _form);

        _sanctionNotifier.Received(1).NotifySanctionApplied(sanction);
    }

    [Fact]
    public void ReportPlayer_AccountSanction_ClosesTheChannelsAfterTheNotice()
    {
        UseSanction(SanctionScope.Account);

        _reportService.ReportPlayer(SessionToken, _form);

        Received.InOrder(NotifyAndThenCloseChannels);
    }

    [Fact]
    public void ReportPlayer_ChatSanction_KeepsTheChannelsOpen()
    {
        UseSanction(SanctionScope.Chat);

        _reportService.ReportPlayer(SessionToken, _form);

        _sessionChannelCloser.DidNotReceiveWithAnyArgs().CloseAccountChannels(default);
    }

    [Fact]
    public void ReportPlayer_AccountSanction_EndsMatchSearchOfSanctionedAccount()
    {
        UseSanction(SanctionScope.Account);

        _reportService.ReportPlayer(SessionToken, _form);

        _matchmakingPool.Received(1).TryRemove(SanctionedAccountId);
    }

    [Fact]
    public void ReportPlayer_AccountSanction_TakesSanctionedAccountOutOfRoom()
    {
        UseSanction(SanctionScope.Account);

        _reportService.ReportPlayer(SessionToken, _form);

        _roomKeeper.Received(1).Leave(SanctionedAccountId, _now);
    }

    [Fact]
    public void ReportPlayer_AccountSanctionWhileSearching_TakesSanctionedAccountOutOfRoom()
    {
        UseSanction(SanctionScope.Account);
        _matchmakingPool.TryRemove(default).ReturnsForAnyArgs(true);

        _reportService.ReportPlayer(SessionToken, _form);

        _roomKeeper.Received(1).Leave(SanctionedAccountId, Arg.Any<DateTime>());
    }

    [Fact]
    public void ReportPlayer_AccountSanction_AbandonsMatchOfSanctionedAccount()
    {
        UseSanction(SanctionScope.Account);

        _reportService.ReportPlayer(SessionToken, _form);

        _matchAbandonmentService.Received(1).AbandonForSanction(SanctionedAccountId, _now);
    }

    [Fact]
    public void ReportPlayer_RoomSaveFailure_ThrowsNothing()
    {
        UseSanction(SanctionScope.Account);
        _roomKeeper.WhenForAnyArgs(keeper => keeper.Leave(default, default)).Throw(new DbUpdateException());

        Exception? exception = Record.Exception(() => _reportService.ReportPlayer(SessionToken, _form));

        Assert.Null(exception);
    }

    [Fact]
    public void ReportPlayer_RoomDatabaseFailure_ThrowsNothing()
    {
        UseSanction(SanctionScope.Account);
        _roomKeeper.WhenForAnyArgs(keeper => keeper.Leave(default, default)).Throw(new FakeDbException());

        Exception? exception = Record.Exception(() => _reportService.ReportPlayer(SessionToken, _form));

        Assert.Null(exception);
    }

    [Fact]
    public void ReportPlayer_RoomDatabaseFailure_StillAbandonsMatch()
    {
        UseSanction(SanctionScope.Account);
        _roomKeeper.WhenForAnyArgs(keeper => keeper.Leave(default, default)).Throw(new FakeDbException());

        _reportService.ReportPlayer(SessionToken, _form);

        _matchAbandonmentService.Received(1).AbandonForSanction(SanctionedAccountId, Arg.Any<DateTime>());
    }

    [Fact]
    public void ReportPlayer_MatchClosurePending_ThrowsNothing()
    {
        UseSanction(SanctionScope.Account);
        _matchAbandonmentService
            .WhenForAnyArgs(service => service.AbandonForSanction(default, default))
            .Throw(new MatchClosurePendingException(ClosureIncidentId));

        Exception? exception = Record.Exception(() => _reportService.ReportPlayer(SessionToken, _form));

        Assert.Null(exception);
    }

    [Fact]
    public void ReportPlayer_MatchRepositoryFailure_ThrowsNothing()
    {
        UseSanction(SanctionScope.Account);
        _matchAbandonmentService
            .WhenForAnyArgs(service => service.AbandonForSanction(default, default))
            .Throw(new MatchRepositoryException());

        Exception? exception = Record.Exception(() => _reportService.ReportPlayer(SessionToken, _form));

        Assert.Null(exception);
    }

    [Fact]
    public void ReportPlayer_MatchRepositoryFailure_StillNotifiesSanction()
    {
        Sanction sanction = UseSanction(SanctionScope.Account);
        _matchAbandonmentService
            .WhenForAnyArgs(service => service.AbandonForSanction(default, default))
            .Throw(new MatchRepositoryException());

        _reportService.ReportPlayer(SessionToken, _form);

        _sanctionNotifier.Received(1).NotifySanctionApplied(sanction);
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

    private void NotifyAndThenCloseChannels()
    {
        _sanctionNotifier.NotifySanctionApplied(Arg.Any<Sanction>());
        _sessionChannelCloser.CloseAccountChannels(SanctionedAccountId);
    }

    private Sanction UseSanction(SanctionScope scope)
    {
        var sanction = new Sanction(SanctionedAccountId, scope, _sanctionEnd);
        _playerReportService.ReportPlayer(default!, default!).ReturnsForAnyArgs(Lookup.Found(sanction));
        return sanction;
    }
}
