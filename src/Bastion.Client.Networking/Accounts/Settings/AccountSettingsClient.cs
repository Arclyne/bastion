using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts.Accounts.Settings;

namespace Bastion.Client.Networking.Accounts.Settings;

public sealed class AccountSettingsClient : IAccountSettingsClient
{
    private readonly IServiceChannel<IAccountSettingsService> _channel;

    public AccountSettingsClient(IServiceChannel<IAccountSettingsService> channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        _channel = channel;
    }

    public int ChangePassword(string sessionToken, string currentPassword, string newPassword)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(currentPassword);
        ArgumentNullException.ThrowIfNull(newPassword);

        var form = new PasswordChangeForm
        {
            CurrentPassword = currentPassword,
            NewPassword = newPassword,
        };
        Func<IAccountSettingsService, int> changePassword = service => service.ChangePassword(sessionToken, form);
        return Call(changePassword);
    }

    public void ChangePreferredLanguage(string sessionToken, string languageCode)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(languageCode);

        Func<IAccountSettingsService, bool> changeLanguage =
            service => CompleteLanguageChange(service, sessionToken, languageCode);
        Call(changeLanguage);
    }

    public void LogOut(string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Func<IAccountSettingsService, bool> logOut = service => CompleteLogOut(service, sessionToken);
        Call(logOut);
    }

    private static bool CompleteLanguageChange(
        IAccountSettingsService service,
        string sessionToken,
        string languageCode)
    {
        service.ChangePreferredLanguage(sessionToken, languageCode);
        return true;
    }

    private static bool CompleteLogOut(IAccountSettingsService service, string sessionToken)
    {
        service.LogOut(sessionToken);
        return true;
    }

    private TResult Call<TResult>(Func<IAccountSettingsService, TResult> operation)
    {
        try
        {
            return _channel.Call(operation);
        }
        catch (CommunicationException ex)
        {
            throw AccountContractTranslator.ToServiceCallException(ex);
        }
        catch (TimeoutException ex)
        {
            throw AccountContractTranslator.ToServiceCallException(ex);
        }
    }
}
