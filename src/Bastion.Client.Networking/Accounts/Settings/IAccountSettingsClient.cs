namespace Bastion.Client.Networking.Accounts.Settings;

public interface IAccountSettingsClient
{
    int ChangePassword(string sessionToken, string currentPassword, string newPassword);

    void ChangePreferredLanguage(string sessionToken, string languageCode);

    void LogOut(string sessionToken);
}
