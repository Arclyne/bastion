namespace Bastion.Server.Application.Accounts.TwoFactor;

public enum AuthenticatorCodeRejection
{
    WrongCode,
    AttemptsExhausted,
    CodeAlreadyUsed,
}
