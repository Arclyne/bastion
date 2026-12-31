using Bastion.Domain.Accounts;

namespace Bastion.Server.Application.Mail;

public interface IAccountNoticeSender
{
    void Send(Account account, VerificationEmailKind notice);
}
