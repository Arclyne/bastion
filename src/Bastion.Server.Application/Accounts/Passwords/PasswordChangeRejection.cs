namespace Bastion.Server.Application.Accounts.Passwords;

public enum PasswordChangeRejection
{
    WrongPassword,
    SamePassword,
    PolicyNotMet,
    GuestAccount,
}
