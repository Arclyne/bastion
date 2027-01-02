namespace Bastion.Server.Application.Sessions;

public interface IPlayingDevice
{
    bool IsConnected(PlayerSession session);

    bool IsPlaying(PlayerSession session);

    bool HasPlayingDevice(int accountId);

    bool HasChosenAnotherDevice(PlayerSession session);

    void MoveTo(PlayerSession session);
}
