using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Bastion.Contracts.MatchHistory;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.MatchHistory;
using CoreWCF.Configuration;
using CoreWCF.Description;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using ServerBinding = CoreWCF.NetTcpBinding;
using ServerSecurityMode = CoreWCF.SecurityMode;

namespace Bastion.Server.Host.Tests.Hosting;

public sealed class FailingServiceTestHost : IAsyncDisposable
{
    private const string EndpointPath = "/MatchHistory";
    private const int AnyFreePort = 0;

    private readonly WebApplication _application;

    private FailingServiceTestHost(WebApplication application, int port)
    {
        _application = application;
        EndpointAddress = new Uri($"net.tcp://localhost:{port}{EndpointPath}");
    }

    public Uri EndpointAddress { get; }

    public static async Task<FailingServiceTestHost> StartAsync(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);

        int port = FindFreePort();
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseNetTcp(port);
        builder.Services.AddServiceModelServices();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IServiceBehavior, ServiceFailureHandler>();
        IPlayedMatchService playedMatchService = Substitute.For<IPlayedMatchService>();
        playedMatchService.ListPlayedMatches(default!, default!, default).ThrowsForAnyArgs(failure);
        builder.Services.AddSingleton(playedMatchService);
        builder.Services.AddTransient<MatchHistoryService>();
        WebApplication application = builder.Build();
        application.UseServiceModel(AddMatchHistoryEndpoint);
        await application.StartAsync();
        return new FailingServiceTestHost(application, port);
    }

    public async ValueTask DisposeAsync()
    {
        await _application.StopAsync();
        await _application.DisposeAsync();
    }

    private static void AddMatchHistoryEndpoint(IServiceBuilder serviceBuilder)
    {
        var binding = new ServerBinding(ServerSecurityMode.None);
        serviceBuilder.AddService<MatchHistoryService>();
        serviceBuilder.AddServiceEndpoint<MatchHistoryService, IMatchHistoryService>(binding, EndpointPath);
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, AnyFreePort);
        listener.Start();
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        int port = endpoint.Port;
        listener.Stop();
        return port;
    }
}
