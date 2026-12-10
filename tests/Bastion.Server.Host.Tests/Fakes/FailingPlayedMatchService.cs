using System;
using Bastion.Server.Application.PlayedMatches;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FailingPlayedMatchService : IPlayedMatchService
{
    private readonly Exception _failure;

    public FailingPlayedMatchService(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);

        _failure = failure;
    }

    public PlayedMatchPage ListPlayedMatches(string sessionToken, PlayedMatchSelection selection, DateTime now)
    {
        throw _failure;
    }
}
