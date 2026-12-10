using System;
using Bastion.Contracts.MatchHistory;
using Bastion.Server.Host.MatchHistory;
using CoreWCF.Configuration;
using ServerBinding = CoreWCF.NetTcpBinding;
using ServerSecurityMode = CoreWCF.SecurityMode;

namespace Bastion.Server.Host.Tests.Hosting;

public static class MatchHistoryTestEndpoint
{
    private const string Path = "/MatchHistory";

    public static Uri CreateAddress(int port)
    {
        return new Uri($"net.tcp://localhost:{port}{Path}");
    }

    public static void Add(IServiceBuilder serviceBuilder)
    {
        ArgumentNullException.ThrowIfNull(serviceBuilder);

        var binding = new ServerBinding(ServerSecurityMode.None);
        serviceBuilder.AddService<MatchHistoryService>();
        serviceBuilder.AddServiceEndpoint<MatchHistoryService, IMatchHistoryService>(binding, Path);
    }
}
