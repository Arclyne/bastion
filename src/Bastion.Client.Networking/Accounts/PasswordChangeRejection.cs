namespace Bastion.Client.Networking.Accounts;

public enum PasswordChangeRejection
{
    WrongPassword,
    SamePassword,
    PolicyNotMet,
    GuestAccount,
}
