namespace Bastion.Client.Networking.MatchHistory;

public interface IMatchHistoryClient
{
    HistoryPage ListMatchHistory(string sessionToken, MatchHistoryQuery query);
}
