using System;
using System.Threading.Tasks;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Host.MatchHistory;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Bastion.Server.Host.Tests.Hosting;

public sealed class MatchHistoryTestHost : IAsyncDisposable
{
    private readonly WebApplication _application;

    private MatchHistoryTestHost(WebApplication application, int port)
    {
        _application = application;
        EndpointAddress = MatchHistoryTestEndpoint.CreateAddress(port);
    }

    public Uri EndpointAddress { get; }

    public static async Task<MatchHistoryTestHost> StartAsync(PortInstanceLog log)
    {
        ArgumentNullException.ThrowIfNull(log);

        int port = FreeTcpPort.Find();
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
        application.UseServiceModel(MatchHistoryTestEndpoint.Add);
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
}
