using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Reports;
using Xunit;

namespace Bastion.Client.Tests.Reports;

public sealed class TestReportClient
{
    private const string SessionToken = "session-token";
    private const string ReportedNickname = "kobo";
    private const string Description = "Me insultó en el chat.";
    private const int MatchId = 42;
    private const int RemainingWaitMinutes = 17;
    private const ReportRejectionReason UnknownReason = (ReportRejectionReason)99;

    private readonly FakeReportService _service = new();
    private readonly ReportClient _reportClient;

    public TestReportClient()
    {
        var channel = new FakeServiceChannel<IReportService>(_service);
        _reportClient = new ReportClient(channel);
    }

    public static TheoryData<ReportRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<ReportRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void ReportPlayer_RejectedFault_ThrowsSameRejection(ReportRejectionReason reason)
    {
        var fault = new ReportRejectedFault { Reason = reason };
        _service.Failure = new FaultException<ReportRejectedFault>(fault);
        ReportRequest request = CreateRequest();
        Action reportPlayer = () => _reportClient.ReportPlayer(SessionToken, request);

        Exception? exception = Record.Exception(reportPlayer);

        var rejected = exception as ReportRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void ReportPlayer_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new ReportRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<ReportRejectedFault>(fault);
        ReportRequest request = CreateRequest();

        Action reportPlayer = () => _reportClient.ReportPlayer(SessionToken, request);

        Assert.Throws<ArgumentOutOfRangeException>(reportPlayer);
    }

    [Fact]
    public void ReportPlayer_MatchReport_SendsReason()
    {
        ReportRequest request = CreateRequest();

        _reportClient.ReportPlayer(SessionToken, request);

        Assert.Equal(PlayerReportReason.Harassment, _service.LastForm?.Reason);
    }

    [Fact]
    public void ReportPlayer_MatchReport_SendsMatch()
    {
        ReportRequest request = CreateRequest();

        _reportClient.ReportPlayer(SessionToken, request);

        Assert.Equal(MatchId, _service.LastForm?.MatchId);
    }

    [Fact]
    public void ReportPlayer_RoomReport_SendsTheRoomFlag()
    {
        ReportRequest request = CreateRequest() with
        {
            MatchId = null,
            IsFromRoom = true,
        };

        _reportClient.ReportPlayer(SessionToken, request);

        Assert.True(_service.LastForm?.IsFromRoom);
    }

    [Fact]
    public void ReportPlayer_AnyReport_SendsTheNickname()
    {
        ReportRequest request = CreateRequest();

        _reportClient.ReportPlayer(SessionToken, request);

        Assert.Equal(ReportedNickname, _service.LastForm?.ReportedNickname);
    }

    [Fact]
    public void ReportPlayer_ThrottledFault_CarriesRemainingWait()
    {
        _service.Failure = CreateThrottledFault();
        ReportRequest request = CreateRequest();
        Action reportPlayer = () => _reportClient.ReportPlayer(SessionToken, request);

        Exception? exception = Record.Exception(reportPlayer);

        Assert.Equal(RemainingWaitMinutes, (exception as ReportRejectedException)?.RemainingWaitMinutes);
    }

    [Fact]
    public void ReportPlayer_UntypedFault_ThrowsServerErrorException()
    {
        _service.Failure = new FaultException();
        ReportRequest request = CreateRequest();

        Action reportPlayer = () => _reportClient.ReportPlayer(SessionToken, request);

        Assert.Throws<ServerErrorException>(reportPlayer);
    }

    [Fact]
    public void ReportPlayer_LostConnection_ThrowsConnectionLostException()
    {
        _service.Failure = new CommunicationException();
        ReportRequest request = CreateRequest();

        Action reportPlayer = () => _reportClient.ReportPlayer(SessionToken, request);

        Assert.Throws<ConnectionLostException>(reportPlayer);
    }

    private static FaultException<ReportRejectedFault> CreateThrottledFault()
    {
        var fault = new ReportRejectedFault
        {
            Reason = ReportRejectionReason.Throttled,
            RemainingWaitMinutes = RemainingWaitMinutes,
        };
        return new FaultException<ReportRejectedFault>(fault);
    }

    private static ReportRequest CreateRequest()
    {
        return new ReportRequest
        {
            ReportedNickname = ReportedNickname,
            Conduct = ReportedConduct.Harassment,
            Description = Description,
            MatchId = MatchId,
        };
    }
}
