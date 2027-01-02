namespace Bastion.Server.Application.Accounts.Passwords;

public enum PasswordVerdict
{
    Accepted,
    WrongPassword,
    LockStarted,
    AccountLocked,
}
