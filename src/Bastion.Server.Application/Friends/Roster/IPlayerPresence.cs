namespace Bastion.Server.Application.Friends.Roster;

public interface IPlayerPresence
{
    bool IsPlayerConnected(int accountId);
}
