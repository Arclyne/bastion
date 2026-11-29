using Bastion.Client.Networking.Accounts;

namespace Bastion.Client.Screens;

public interface INavigator
{
    void ShowLogin();

    void ShowLoginCode(PendingVerification pendingVerification);

    void ShowMainMenu(LoggedInSession session);
}
