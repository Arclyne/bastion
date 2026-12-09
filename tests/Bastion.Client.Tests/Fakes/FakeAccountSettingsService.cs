using System;
using Bastion.Contracts.Accounts;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeAccountSettingsService : IAccountSettingsService
{
    public int ChangePasswordAnswer { get; set; }

    public Exception? Failure { get; set; }

    public string? ReceivedSessionToken { get; private set; }

    public PasswordChangeForm? ReceivedForm { get; private set; }

    public int ChangePassword(string? sessionToken, PasswordChangeForm? form)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedForm = form;
        FakeFailure.ThrowIfSet(Failure);
        return ChangePasswordAnswer;
    }

    public void LogOut(string? sessionToken)
    {
        ReceivedSessionToken = sessionToken;
        FakeFailure.ThrowIfSet(Failure);
    }
}
