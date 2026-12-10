namespace Bastion.Client.Networking.Accounts.Settings;

public enum PasswordChangeRejection
{
    WrongPassword,
    SamePassword,
    PolicyNotMet,
    GuestAccount,
}
