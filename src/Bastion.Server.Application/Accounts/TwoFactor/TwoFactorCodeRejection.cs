namespace Bastion.Server.Application.Accounts.TwoFactor;

public enum TwoFactorCodeRejection
{
    WrongCode,
    AttemptsExhausted,
    CodeAlreadyUsed,
}
