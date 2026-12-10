using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

namespace Bastion.Server.Host.Tests.Fakes;

public static class HostedServiceStopper
{
    private const int StopLimitSeconds = 5;

    public static async Task StopAsync(IHostedService service)
    {
        using var stopLimit = new CancellationTokenSource(TimeSpan.FromSeconds(StopLimitSeconds));
        await service.StopAsync(stopLimit.Token);
    }
}
