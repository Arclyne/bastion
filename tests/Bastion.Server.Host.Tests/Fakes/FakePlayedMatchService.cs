using System;
using Bastion.Server.Application.PlayedMatches;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakePlayedMatchService : IPlayedMatchService
{
    private const int FirstPageIndex = 0;
    private const int OnePage = 1;

    public PlayedMatchPage PageAnswer { get; set; } = new([], FirstPageIndex, OnePage);

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public PlayedMatchSelection ReceivedSelection { get; private set; } = new([], [], FirstPageIndex);

    public DateTime ReceivedNow { get; private set; }

    public PlayedMatchPage ListPlayedMatches(string sessionToken, PlayedMatchSelection selection, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedSelection = selection;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
        return PageAnswer;
    }
}
