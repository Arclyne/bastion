using System;
using Bastion.Client.Networking.Accounts;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeAccountSettingsClient : IAccountSettingsClient
{
    public FakeAccountSettingsClient()
    {
        LastCurrentPassword = string.Empty;
        LastNewPassword = string.Empty;
    }

    public int ClosedSessionCount { get; set; }

    public Exception? ChangeFailure { get; set; }

    public Exception? LogoutFailure { get; set; }

    public string LastCurrentPassword { get; private set; }

    public string LastNewPassword { get; private set; }

    public int ChangeCount { get; private set; }

    public int LogoutCount { get; private set; }

    public int ChangePassword(string sessionToken, string currentPassword, string newPassword)
    {
        ChangeCount++;
        LastCurrentPassword = currentPassword;
        LastNewPassword = newPassword;
        if (ChangeFailure is not null)
        {
            throw ChangeFailure;
        }

        return ClosedSessionCount;
    }

    public void LogOut(string sessionToken)
    {
        LogoutCount++;
        if (LogoutFailure is not null)
        {
            throw LogoutFailure;
        }
    }
}
