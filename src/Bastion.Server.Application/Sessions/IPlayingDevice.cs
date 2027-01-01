namespace Bastion.Server.Application.Sessions;

public interface IPlayingDevice
{
    bool IsConnected(PlayerSession session);

    bool IsPlaying(PlayerSession session);

    void MoveTo(PlayerSession session);
}
