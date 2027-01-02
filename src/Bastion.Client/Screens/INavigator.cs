using Bastion.Client.Networking.Accounts;
using Bastion.Client.Screens.Registration;

namespace Bastion.Client.Screens;

public interface INavigator
{
    void ShowLogin();

    void ReturnToLogin(string identifier);

    void ShowLoginCode(PendingVerification pendingVerification, string identifier);

    void ShowMainMenu(LoggedInSession session);

    void ShowRegistration();

    void ShowEmailVerification(PendingAccount pendingAccount);

    void ShowLoginAfterVerification(string identifier);

    void ExitGame();
}
