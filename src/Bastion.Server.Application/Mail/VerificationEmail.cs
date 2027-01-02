using System;
using Bastion.Domain.Accounts;

namespace Bastion.Server.Application.Mail;

public sealed class VerificationEmail
{
    public required string Recipient { get; init; }

    public required string Nickname { get; init; }

    public required string Code { get; init; }

    public required string Language { get; init; }

    public required VerificationEmailKind Kind { get; init; }

    public static VerificationEmail Create(Account account, string code, VerificationEmailKind kind)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(code);

        string recipient = account.RequireEmail();
        var email = new VerificationEmail
        {
            Recipient = recipient,
            Nickname = account.Nickname,
            Code = code,
            Language = account.PreferredLanguage,
            Kind = kind,
        };
        return email;
    }
}
