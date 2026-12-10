using System.Net;
using System.Net.Sockets;

namespace Bastion.Server.Host.Tests.Hosting;

public static class FreeTcpPort
{
    private const int AnyFreePort = 0;

    public static int Find()
    {
        using var listener = new TcpListener(IPAddress.Loopback, AnyFreePort);
        listener.Start();
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        int port = endpoint.Port;
        listener.Stop();
        return port;
    }
}
