using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Bastion.Contracts.MatchHistory;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Host.MatchHistory;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ServerBinding = CoreWCF.NetTcpBinding;
using ServerSecurityMode = CoreWCF.SecurityMode;

namespace Bastion.Server.Host.Tests.Hosting;

public sealed class MatchHistoryTestHost : IAsyncDisposable
{
    private const string EndpointPath = "/MatchHistory";
    private const int AnyFreePort = 0;

    private readonly WebApplication _application;

    private MatchHistoryTestHost(WebApplication application, int port)
    {
        _application = application;
        EndpointAddress = new Uri($"net.tcp://localhost:{port}{EndpointPath}");
    }

    public Uri EndpointAddress { get; }

    public static async Task<MatchHistoryTestHost> StartAsync(PortInstanceLog log)
    {
        ArgumentNullException.ThrowIfNull(log);

        int port = FindFreePort();
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Host.UseDefaultServiceProvider(EnableScopeValidation);
        builder.WebHost.UseNetTcp(port);
        builder.Services.AddServiceModelServices();
        builder.Services.AddSingleton(log);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScoped<IPlayedMatchService, TrackedPlayedMatchService>();
        builder.Services.AddTransient<MatchHistoryService>();
        WebApplication application = builder.Build();
        application.UseServiceModel(AddMatchHistoryEndpoint);
        await application.StartAsync();
        return new MatchHistoryTestHost(application, port);
    }

    public async ValueTask DisposeAsync()
    {
        await _application.StopAsync();
        await _application.DisposeAsync();
    }

    private static void EnableScopeValidation(ServiceProviderOptions options)
    {
        options.ValidateScopes = true;
        options.ValidateOnBuild = true;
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
