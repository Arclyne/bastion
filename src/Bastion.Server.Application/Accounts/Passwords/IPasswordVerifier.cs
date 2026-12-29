using Bastion.Domain.Accounts;

namespace Bastion.Server.Application.Accounts.Passwords;

public interface IPasswordVerifier
{
    bool CheckPassword(Account account, PasswordAttempt attempt);
}
