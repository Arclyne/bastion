using System;
using Bastion.Domain.Accounts;

namespace Bastion.Server.Application.Tests.Accounts;

public static class AccountSampleFactory
{
    private const string FriendCode = "MRT4KQ";

    private static readonly DateOnly _birthDate = new DateOnly(2010, 6, 15);
    private static readonly DateTime _registeredAt = new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);

    private static readonly TermsAcceptance _terms = new TermsAcceptance(
        TermsOfUse.CurrentVersion,
        AccountPolicy.SpanishLanguageCode);

    public static Account CreatePending(string nickname, string email)
    {
        return CreatePendingWithFriendCode(nickname, email, FriendCode);
    }

    public static Account CreatePendingWithFriendCode(string nickname, string email, string friendCode)
    {
        var registration = new NewPlayerAccount
        {
            Nickname = nickname,
            Email = email,
            BirthDate = _birthDate,
            PreferredLanguage = AccountPolicy.SpanishLanguageCode,
            FriendCode = friendCode,
            Terms = _terms,
        };
        return new Account(registration, _registeredAt);
    }
}
