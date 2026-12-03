namespace Bastion.Server.Application.Accounts;

public enum AuthenticatorCodeRejection
{
    WrongCode,
    AttemptsExhausted,
    CodeAlreadyUsed,
}
