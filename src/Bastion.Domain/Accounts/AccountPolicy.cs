using System.Linq;
using System.Text.RegularExpressions;
using Bastion.Domain.Text;

namespace Bastion.Domain.Accounts;

public static class AccountPolicy
{
    public const int MinimumNicknameLength = 3;
    public const int MaximumNicknameLength = 30;
    public const int MaximumEmailLength = 254;
    public const int MaximumLoginIdentifierLength = MaximumEmailLength;
    public const string EnglishLanguageCode = "en";
    public const string SpanishLanguageCode = "es-MX";

    private const string EmailLocalCharacter = @"[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]";
    private const string EmailDomainLabel = @"[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?";
    private const string EmailLocalPart = $@"{EmailLocalCharacter}+(?:\.{EmailLocalCharacter}+)*";
    private const string EmailDomain = $@"{EmailDomainLabel}(?:\.{EmailDomainLabel})+";
    private const string LoginEmailLocalCharacter = @"[\p{L}\p{M}\p{Nd}!#$%&'*+/=?^_`{|}~-]";
    private const string LoginEmailDomainLabel = @"[\p{L}\p{M}\p{Nd}](?:[\p{L}\p{M}\p{Nd}-]{0,61}[\p{L}\p{M}\p{Nd}])?";
    private const string LoginEmailLocalPart = $@"{LoginEmailLocalCharacter}+(?:\.{LoginEmailLocalCharacter}+)*";
    private const string LoginEmailDomain = $@"{LoginEmailDomainLabel}(?:\.{LoginEmailDomainLabel})+";

    private static readonly Regex _nicknameCharacters = TextPattern.Create(@"^[A-Za-z0-9_ÁÉÍÓÚÜÑáéíóúüñ]+\z");

    private static readonly Regex _emailPattern = TextPattern.Create($@"^{EmailLocalPart}@{EmailDomain}\z");

    private static readonly Regex _loginEmailPattern = TextPattern.Create(
        $@"^{LoginEmailLocalPart}@{LoginEmailDomain}\z");

    private static readonly string[] _supportedLanguageCodes = [EnglishLanguageCode, SpanishLanguageCode];

    public static bool IsValidNickname(string? nickname)
    {
        if (nickname is null || nickname.Length < MinimumNicknameLength || nickname.Length > MaximumNicknameLength)
        {
            return false;
        }

        return _nicknameCharacters.IsMatch(nickname);
    }

    public static bool IsValidEmail(string? email)
    {
        if (email is null || email.Length > MaximumEmailLength)
        {
            return false;
        }

        return _emailPattern.IsMatch(email);
    }

    public static bool IsValidLoginIdentifier(string? identifier)
    {
        return IsValidNickname(identifier) || IsValidLoginEmail(identifier);
    }

    public static bool IsSupportedLanguage(string? languageCode)
    {
        return languageCode is not null && _supportedLanguageCodes.Contains(languageCode);
    }

    private static bool IsValidLoginEmail(string? email)
    {
        if (email is null || email.Length > MaximumEmailLength)
        {
            return false;
        }

        return _loginEmailPattern.IsMatch(email);
    }
}
