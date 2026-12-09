using System;
using Bastion.Contracts.Accounts;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeAccountSettingsService : IAccountSettingsService
{
    public Exception? Failure { get; set; }

    public int ChangePassword(string? sessionToken, PasswordChangeForm? form)
    {
        ThrowFailureIfSet();
        return default;
    }

    public void LogOut(string? sessionToken)
    {
        ThrowFailureIfSet();
    }

    private void ThrowFailureIfSet()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
