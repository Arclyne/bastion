namespace Bastion.Server.Application.Sessions;

public interface IPlayingDevice
{
    bool IsConnected(PlayerSession session);

    bool IsPlaying(PlayerSession session);

    bool HasPlayingDevice(int accountId);

    void MoveTo(PlayerSession session);
}
