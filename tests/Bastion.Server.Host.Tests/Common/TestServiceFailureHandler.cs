using System;
using System.ServiceModel;
using System.Threading.Tasks;
using Bastion.Contracts.MatchHistory;
using Bastion.Server.Application.Matches;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Tests.Fakes;
using Bastion.Server.Host.Tests.Hosting;
using Xunit;
using ServerFaultException = CoreWCF.FaultException;
using ServerMessage = CoreWCF.Channels.Message;
using ServerMessageFault = CoreWCF.Channels.MessageFault;
using ServerMessageVersion = CoreWCF.Channels.MessageVersion;

namespace Bastion.Server.Host.Tests.Common;

public sealed class TestServiceFailureHandler
{
    private const string IncidentPattern = "IncidentId=[0-9a-f]{32}$";
    private const string SessionToken = "open-session-token";
    private const string TranslatedReason = "The session is not open.";
    private const string UnexpectedMessage = "A translator met a value it does not know.";
    private const int FirstPageIndex = 0;
    private const int MaxFaultSize = 65536;

    private static readonly ServerMessageVersion _version = ServerMessageVersion.Soap12WSAddressing10;

    private readonly ServiceFailureHandler _handler = new();

    [Fact]
    public void ProvideFault_TranslatedFault_LeavesFaultToService()
    {
        var translatedFault = new ServerFaultException(TranslatedReason);
        ServerMessage fault = null!;

        _handler.ProvideFault(translatedFault, _version, ref fault);

        Assert.Null(fault);
    }

    [Fact]
    public void ProvideFault_DatabaseFailure_GivesServerFailureReason()
    {
        string reason = ProvideReason(new FakeDbException());

        Assert.StartsWith(ServiceFailureHandler.ServerFailureReason, reason, StringComparison.Ordinal);
    }

    [Fact]
    public void ProvideFault_DatabaseFailure_AddsIncidentId()
    {
        string reason = ProvideReason(new FakeDbException());

        Assert.Matches(IncidentPattern, reason);
    }

    [Fact]
    public void ProvideFault_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        string reason = ProvideReason(new FakeDbException());

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, reason, StringComparison.Ordinal);
    }

    [Fact]
    public void ProvideFault_RepositoryFailure_GivesServerFailureReason()
    {
        string reason = ProvideReason(new MatchRepositoryException());

        Assert.StartsWith(ServiceFailureHandler.ServerFailureReason, reason, StringComparison.Ordinal);
    }

    [Fact]
    public void ProvideFault_UnexpectedFailure_KeepsItsMessageOut()
    {
        string reason = ProvideReason(new InvalidOperationException(UnexpectedMessage));

        Assert.DoesNotContain(UnexpectedMessage, reason, StringComparison.Ordinal);
    }

    [Fact]
    public void HandleError_AnyFailure_LeavesSessionDecisionToFault()
    {
        bool isHandled = _handler.HandleError(new FakeDbException());

        Assert.False(isHandled);
    }

    [Fact]
    public async Task ServiceCall_DatabaseFailure_ReachesClientAsServerFailure()
    {
        FaultException fault = await CallFailingServiceAsync(new FakeDbException());

        Assert.Matches(IncidentPattern, fault.Message);
    }

    [Fact]
    public async Task ServiceCall_UnexpectedFailure_ReachesClientAsServerFailure()
    {
        FaultException fault = await CallFailingServiceAsync(new InvalidOperationException(UnexpectedMessage));

        Assert.StartsWith(ServiceFailureHandler.ServerFailureReason, fault.Message, StringComparison.Ordinal);
    }

    private string ProvideReason(Exception failure)
    {
        ServerMessage fault = null!;
        _handler.ProvideFault(failure, _version, ref fault);
        Assert.NotNull(fault);
        var messageFault = ServerMessageFault.CreateFault(fault, MaxFaultSize);
        return messageFault.Reason.GetMatchingTranslation().Text;
    }

    private static async Task<FaultException> CallFailingServiceAsync(Exception failure)
    {
        await using FailingServiceTestHost host = await FailingServiceTestHost.StartAsync(failure);
        var binding = new NetTcpBinding(SecurityMode.None);
        var address = new EndpointAddress(host.EndpointAddress);
        using var factory = new ChannelFactory<IMatchHistoryService>(binding, address);
        IMatchHistoryService channel = factory.CreateChannel();
        var selection = new MatchHistorySelection
        {
            GameMode = MatchHistoryModeFilter.Any,
            EndReason = MatchHistoryEndFilter.Any,
            PageIndex = FirstPageIndex,
        };
        Action listMatchHistory = () => channel.ListMatchHistory(SessionToken, selection);
        FaultException fault = Assert.Throws<FaultException>(listMatchHistory);
        ((ICommunicationObject)channel).Abort();
        return fault;
    }
}
