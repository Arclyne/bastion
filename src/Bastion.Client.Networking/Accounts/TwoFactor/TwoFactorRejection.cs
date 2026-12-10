namespace Bastion.Client.Networking.Accounts.TwoFactor;

public enum TwoFactorRejection
{
    WrongCode,
    AttemptsExhausted,
    CodeAlreadyUsed,
    WrongPassword,
    AlreadyEnabled,
    AlreadyDisabled,
    GuestAccount,
}
