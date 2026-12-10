namespace Bastion.Client.Networking.Accounts.Login;

public interface IAccountClient
{
    LoggedInSession LogIn(LoginCredentials credentials);

    LoggedInSession CompleteLogIn(PendingVerification pendingVerification, string authenticatorCode);

    void AbandonLogIn(PendingVerification pendingVerification);

    LoggedInSession EnterAsGuest();
}
