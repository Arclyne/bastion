using System;
using System.Text.RegularExpressions;
using Bastion.Domain.Text;

namespace Bastion.Domain.Accounts;

public static class VerificationCodePolicy
{
    public const int Length = 6;
    public const string Alphabet = "0123456789";

    private const int RegistrationValidityHours = 24;
    private const int TwoFactorValidityMinutes = 5;
    private const int ResendIntervalMinutes = 5;
    private const int EmailCodeIntervalMinutes = 1;

    private static readonly Regex _codePattern = TextPattern.Create($@"^[{Alphabet}]{{{Length}}}\z");

    public static TimeSpan RegistrationValidity { get; } = TimeSpan.FromHours(RegistrationValidityHours);

    public static TimeSpan TwoFactorValidity { get; } = TimeSpan.FromMinutes(TwoFactorValidityMinutes);

    public static TimeSpan ResendInterval { get; } = TimeSpan.FromMinutes(ResendIntervalMinutes);

    public static TimeSpan EmailCodeInterval { get; } = TimeSpan.FromMinutes(EmailCodeIntervalMinutes);

    public static bool IsValid(string? code)
    {
        return code is not null && _codePattern.IsMatch(code);
    }
}
