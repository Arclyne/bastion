namespace Bastion.Server.Application.Accounts;

public enum AccountRestriction
{
    Locked,
    Pending,
    Suspended,
    Banned,
    TooManyAttempts,
}
