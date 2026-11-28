namespace Bastion.Server.Application.Accounts;

public enum TwoFactorRejection
{
    WrongCode,
    AttemptsExhausted,
    CodeAlreadyUsed,
    WrongPassword,
    AlreadyEnabled,
    AlreadyDisabled,
}
