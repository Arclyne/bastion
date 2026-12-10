using System;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Profiles;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeProfileEditService : IProfileEditService
{
    private const byte NoIconId = 0;

    public EditableProfile ProfileAnswer { get; set; } = new(NoIconId, []);

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public DateTime ReceivedNow { get; private set; }

    public SessionAttempt ReceivedAttempt { get; private set; } = FakeConnections.NoSessionAttempt;

    public EditableProfile ReceivedProfile { get; private set; } = new(NoIconId, []);

    public EditableProfile GetEditableProfile(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
        return ProfileAnswer;
    }

    public EditableProfile SaveProfile(SessionAttempt attempt, EditableProfile profile)
    {
        ReceivedAttempt = attempt;
        ReceivedProfile = profile;
        FakeFailure.ThrowIfSet(Failure);
        return ProfileAnswer;
    }
}
