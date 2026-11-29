using System;

namespace Bastion.Domain.Accounts;

public sealed class NewPlayerAccount
{
    public required string Nickname { get; init; }

    public required string Email { get; init; }

    public required DateOnly BirthDate { get; init; }

    public required string PreferredLanguage { get; init; }

    public required string FriendCode { get; init; }

    public required TermsAcceptance Terms { get; init; }
}
