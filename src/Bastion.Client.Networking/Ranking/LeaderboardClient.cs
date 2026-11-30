using System;
using System.Collections.Generic;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts.Leaderboards;

namespace Bastion.Client.Networking.Ranking;

public sealed class LeaderboardClient : ILeaderboardClient
{
    private readonly IServiceChannel<ILeaderboardService> _channel;

    public LeaderboardClient(IServiceChannel<ILeaderboardService> channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        _channel = channel;
    }

    public RankingPage ListLeaderboardPage(string sessionToken, RankingSelection selection)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(selection);

        var leaderboardSelection = LeaderboardContractTranslator.ToLeaderboardSelection(selection);
        Func<ILeaderboardService, LeaderboardPage> listLeaderboardPage = service => service.ListLeaderboardPage(
            sessionToken,
            leaderboardSelection);
        LeaderboardPage page = Call(listLeaderboardPage);
        return LeaderboardContractTranslator.ToRankingPage(page);
    }

    public IReadOnlyList<RankingEntry> SearchLeaderboardPlayers(string sessionToken, RankingSearchTerm searchTerm)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(searchTerm);

        var leaderboardSearchTerm = LeaderboardContractTranslator.ToLeaderboardSearchTerm(searchTerm);
        Func<ILeaderboardService, LeaderboardEntry[]> searchPlayers = service => service.SearchLeaderboardPlayers(
            sessionToken,
            leaderboardSearchTerm);
        LeaderboardEntry[] entries = Call(searchPlayers);
        return LeaderboardContractTranslator.ToRankingEntries(entries);
    }

    private TResult Call<TResult>(Func<ILeaderboardService, TResult> operation)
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
        if (cause is FaultException<LeaderboardRejectedFault> rejected)
        {
            RankingRejection rejection = LeaderboardContractTranslator.ToRejection(rejected.Detail.Reason);
            return new RankingRejectedException(rejection, cause);
        }

        return ServiceFailureTranslator.ToServiceCallException(cause);
    }
}
