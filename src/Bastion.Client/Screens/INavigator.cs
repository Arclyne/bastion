using Bastion.Client.Networking.Accounts;
using Bastion.Client.Screens.Registration;

namespace Bastion.Client.Screens;

public interface INavigator
{
    void ShowLogin();

    void ShowLoginCode(PendingVerification pendingVerification);

    void ShowMainMenu(LoggedInSession session);

    void ShowRegistration();

    void ShowEmailVerification(PendingAccount pendingAccount);

    void ShowLoginAfterVerification(string identifier);
}
