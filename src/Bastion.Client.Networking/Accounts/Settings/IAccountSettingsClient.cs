namespace Bastion.Client.Networking.Accounts.Settings;

public interface IAccountSettingsClient
{
    int ChangePassword(string sessionToken, string currentPassword, string newPassword);

    void LogOut(string sessionToken);
}
