using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts.MatchHistory;

namespace Bastion.Client.Networking.MatchHistory;

public sealed class MatchHistoryClient : IMatchHistoryClient
{
    private readonly IServiceChannel<IMatchHistoryService> _channel;

    public MatchHistoryClient(IServiceChannel<IMatchHistoryService> channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        _channel = channel;
    }

    public HistoryPage ListMatchHistory(string sessionToken, MatchHistoryQuery query)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(query);

        var selection = MatchHistoryContractTranslator.ToMatchHistorySelection(query);
        Func<IMatchHistoryService, MatchHistoryPage> listMatchHistory = service => service.ListMatchHistory(
            sessionToken,
            selection);
        MatchHistoryPage page = Call(listMatchHistory);
        return MatchHistoryContractTranslator.ToHistoryPage(page);
    }

    private MatchHistoryPage Call(Func<IMatchHistoryService, MatchHistoryPage> operation)
    {
        try
        {
            return _channel.Call(operation);
        }
        catch (CommunicationException ex)
        {
            throw ToServiceCallException(ex);
        }
        catch (TimeoutException ex)
        {
            throw ToServiceCallException(ex);
        }
    }

    private static Exception ToServiceCallException(Exception cause)
    {
        if (cause is FaultException<MatchHistoryRejectedFault> rejected)
        {
            MatchHistoryRejection rejection = MatchHistoryContractTranslator.ToRejection(rejected.Detail.Reason);
            return new MatchHistoryRejectedException(rejection, cause);
        }

        return ServiceFailureTranslator.ToServiceCallException(cause);
    }
}
