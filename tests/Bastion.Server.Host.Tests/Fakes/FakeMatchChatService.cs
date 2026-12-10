using System;
using Bastion.Domain.Chat;
using Bastion.Server.Application.Chat;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchChatService : IMatchChatService
{
    private const int NoMatchId = 0;

    public PostedChatLine PostedLineAnswer { get; set; } = FakeChatLines.NoPostedLine;

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public MatchChatSubmission ReceivedSubmission { get; private set; } = new(NoMatchId, string.Empty);

    public DateTime ReceivedNow { get; private set; }

    public PostedChatLine SendMessage(string sessionToken, MatchChatSubmission submission, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedSubmission = submission;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
        return PostedLineAnswer;
    }
}
