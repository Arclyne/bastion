namespace Bastion.Client.Networking.Channels;

public interface IReconnectionRequester
{
    int ConnectionNumber { get; }

    void RequestReconnection(int connectionNumber);
}
