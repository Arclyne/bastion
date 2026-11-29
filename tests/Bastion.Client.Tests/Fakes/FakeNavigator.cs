using Bastion.Client.Networking.Accounts;
using Bastion.Client.Screens;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeNavigator : INavigator
{
    public int LoginShownCount { get; private set; }

    public PendingVerification? LastPendingVerification { get; private set; }

    public LoggedInSession? LastSession { get; private set; }

    public void ShowLogin()
    {
        LoginShownCount++;
    }

    public void ShowLoginCode(PendingVerification pendingVerification)
    {
        LastPendingVerification = pendingVerification;
    }

    public void ShowMainMenu(LoggedInSession session)
    {
        LastSession = session;
    }
}
