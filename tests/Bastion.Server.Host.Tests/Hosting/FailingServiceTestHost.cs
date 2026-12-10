using System;
using System.Threading.Tasks;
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

namespace Bastion.Server.Host.Tests.Hosting;

public sealed class FailingServiceTestHost : IAsyncDisposable
{
    private readonly WebApplication _application;

    private FailingServiceTestHost(WebApplication application, int port)
    {
        _application = application;
        EndpointAddress = MatchHistoryTestEndpoint.CreateAddress(port);
    }

    public Uri EndpointAddress { get; }

    public static async Task<FailingServiceTestHost> StartAsync(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);

        int port = FreeTcpPort.Find();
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
        application.UseServiceModel(MatchHistoryTestEndpoint.Add);
        await application.StartAsync();
        return new FailingServiceTestHost(application, port);
    }

    public async ValueTask DisposeAsync()
    {
        await _application.StopAsync();
        await _application.DisposeAsync();
    }
}
