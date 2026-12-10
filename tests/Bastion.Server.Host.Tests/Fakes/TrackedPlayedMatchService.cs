using System;
using Bastion.Server.Application.PlayedMatches;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class TrackedPlayedMatchService : IPlayedMatchService, IDisposable
{
    private const int FirstPageIndex = 0;
    private const int NoPages = 0;

    private readonly PortInstanceLog _log;

    public TrackedPlayedMatchService(PortInstanceLog log)
    {
        ArgumentNullException.ThrowIfNull(log);

        _log = log;
        _log.RecordCreated(this);
    }

    public PlayedMatchPage ListPlayedMatches(string sessionToken, PlayedMatchSelection selection, DateTime now)
    {
        return new PlayedMatchPage([], FirstPageIndex, NoPages);
    }

    public void Dispose()
    {
        _log.RecordDisposed();
    }
}
