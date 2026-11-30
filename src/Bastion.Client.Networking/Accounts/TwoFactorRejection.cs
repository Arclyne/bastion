namespace Bastion.Client.Networking.Accounts;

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
