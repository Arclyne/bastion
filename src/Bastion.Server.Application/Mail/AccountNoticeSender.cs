using System;
using Bastion.Domain.Accounts;
using log4net;

namespace Bastion.Server.Application.Mail;

public sealed class AccountNoticeSender : IAccountNoticeSender
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(AccountNoticeSender));

    private readonly IVerificationEmailSender _emailSender;

    public AccountNoticeSender(IVerificationEmailSender emailSender)
    {
        ArgumentNullException.ThrowIfNull(emailSender);

        _emailSender = emailSender;
    }

    public void Send(Account account, VerificationEmailKind notice)
    {
        ArgumentNullException.ThrowIfNull(account);

        var email = VerificationEmail.Create(account, string.Empty, notice);
        try
        {
            _emailSender.Send(email);
        }
        catch (VerificationEmailException ex)
        {
            _logger.Error($"An account notice could not be delivered. Notice={notice}; AccountId={account.AccountId}", ex);
        }
    }
}
