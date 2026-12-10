namespace Bastion.Server.Application.Accounts.TwoFactor;

public enum TwoFactorRejection
{
    WrongPassword,
    AlreadyEnabled,
    AlreadyDisabled,
}
