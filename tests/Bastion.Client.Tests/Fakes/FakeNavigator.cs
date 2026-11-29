using Bastion.Client.Networking.Accounts;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Registration;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeNavigator : INavigator
{
    public int LoginShownCount { get; private set; }

    public PendingVerification? LastPendingVerification { get; private set; }

    public LoggedInSession? LastSession { get; private set; }

    public int RegistrationShownCount { get; private set; }

    public PendingAccount? LastPendingAccount { get; private set; }

    public int LoginAfterVerificationCount { get; private set; }

    public string? LastIdentifierAfterVerification { get; private set; }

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

    public void ShowRegistration()
    {
        RegistrationShownCount++;
    }

    public void ShowEmailVerification(PendingAccount pendingAccount)
    {
        LastPendingAccount = pendingAccount;
    }

    public void ShowLoginAfterVerification(string identifier)
    {
        LoginAfterVerificationCount++;
        LastIdentifierAfterVerification = identifier;
    }
}
