namespace Bastion.Client.Networking.Accounts.TwoFactor;

public interface ITwoFactorClient
{
    bool IsTwoFactorEnabled(string sessionToken);

    AuthenticatorSetup StartEnablingTwoFactor(string sessionToken, string password);

    void CompleteEnablingTwoFactor(string sessionToken, PendingVerification pendingVerification, string authenticatorCode);

    void AbandonEnablingTwoFactor(string sessionToken, PendingVerification pendingVerification);

    PendingVerification StartDisablingTwoFactor(string sessionToken, string password);

    void CompleteDisablingTwoFactor(string sessionToken, PendingVerification pendingVerification, string authenticatorCode);

    void SendRemovalEmailCode(string sessionToken, PendingVerification pendingVerification);

    void CompleteDisablingWithEmailCode(string sessionToken, PendingVerification pendingVerification, string emailCode);

    void AbandonDisablingTwoFactor(string sessionToken, PendingVerification pendingVerification);
}
