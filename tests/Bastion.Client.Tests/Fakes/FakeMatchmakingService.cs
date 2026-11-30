using System;
using Bastion.Contracts.Matchmaking;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeMatchmakingService : IMatchmakingService
{
    public Exception? Failure { get; set; }

    public SearchOptions? StartedOptions { get; private set; }

    public void StartSearch(string? sessionToken, SearchOptions? options)
    {
        StartedOptions = options;
        ThrowFailure();
    }

    public void CancelSearch(string? sessionToken)
    {
        ThrowFailure();
    }

    public void ConfirmPresence(string? sessionToken)
    {
        ThrowFailure();
    }

    private void ThrowFailure()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
