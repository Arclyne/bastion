using System;
using System.Threading;
using Bastion.Domain.Accounts;
using Bastion.Domain.Friends;

namespace Bastion.Server.Adapters.Persistence.Tests;

public static class AccountSampleFactory
{
    private const string FriendCodePrefix = "ZZ";
    private const int FriendCodePrefixLength = 2;
    private const int FriendCodeSuffixLength = FriendCodePolicy.Length - FriendCodePrefixLength;
    private const string EnglishLanguage = "en";
    private const string TermsVersion = "1.0";

    private static readonly DateOnly _birthDate = new(2000, 1, 15);
    private static readonly DateTime _registeredAt = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private static int _lastSampleNumber;

    public static Account Create()
    {
        return Create(CreateRegistration());
    }

    public static Account Create(NewPlayerAccount registration)
    {
        return new Account(registration, _registeredAt);
    }

    public static NewPlayerAccount CreateRegistration()
    {
        int sampleNumber = Interlocked.Increment(ref _lastSampleNumber);
        return CreateRegistration($"sample_{sampleNumber}", sampleNumber);
    }

    public static NewPlayerAccount CreateRegistration(string nicknameStart)
    {
        int sampleNumber = Interlocked.Increment(ref _lastSampleNumber);
        return CreateRegistration($"{nicknameStart}{sampleNumber}", sampleNumber);
    }

    private static NewPlayerAccount CreateRegistration(string nickname, int sampleNumber)
    {
        var registration = new NewPlayerAccount
        {
            Nickname = nickname,
            Email = $"sample{sampleNumber}@example.com",
            BirthDate = _birthDate,
            PreferredLanguage = EnglishLanguage,
            FriendCode = CreateFriendCode(sampleNumber),
            Terms = new TermsAcceptance(TermsVersion, EnglishLanguage),
        };
        return registration;
    }

    private static string CreateFriendCode(int sampleNumber)
    {
        char[] suffix = new char[FriendCodeSuffixLength];
        int remainder = sampleNumber;
        for (int position = FriendCodeSuffixLength - 1; position >= 0; position--)
        {
            suffix[position] = FriendCodePolicy.Alphabet[remainder % FriendCodePolicy.Alphabet.Length];
            remainder /= FriendCodePolicy.Alphabet.Length;
        }

        return FriendCodePrefix + new string(suffix);
    }
}
