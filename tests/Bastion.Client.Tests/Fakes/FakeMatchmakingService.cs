using System;
using Bastion.Contracts.Matchmaking;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeMatchmakingService : IMatchmakingService
{
    public Exception? Failure { get; set; }

    public string? ReceivedOperation { get; private set; }

    public string? ReceivedSessionToken { get; private set; }

    public SearchOptions? ReceivedOptions { get; private set; }

    public void StartSearch(string? sessionToken, SearchOptions? options)
    {
        ReceivedOptions = options;
        Receive(nameof(StartSearch), sessionToken);
    }

    public void CancelSearch(string? sessionToken)
    {
        Receive(nameof(CancelSearch), sessionToken);
    }

    public void ConfirmPresence(string? sessionToken)
    {
        Receive(nameof(ConfirmPresence), sessionToken);
    }

    private void Receive(string operation, string? sessionToken)
    {
        ReceivedOperation = operation;
        ReceivedSessionToken = sessionToken;
        FakeFailure.ThrowIfSet(Failure);
    }
}
