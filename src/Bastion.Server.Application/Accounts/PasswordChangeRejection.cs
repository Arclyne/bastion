namespace Bastion.Server.Application.Accounts;

public enum PasswordChangeRejection
{
    WrongPassword,
    SamePassword,
    PolicyNotMet,
    GuestAccount,
}
