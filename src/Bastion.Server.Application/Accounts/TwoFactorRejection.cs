namespace Bastion.Server.Application.Accounts;

public enum TwoFactorRejection
{
    WrongPassword,
    AlreadyEnabled,
    AlreadyDisabled,
}
