using System;

namespace Bastion.Domain.Accounts;

[Flags]
public enum PasswordShortfalls
{
    None = 0,
    TooShort = 1,
    TooFewCharacterGroups = 2,
    ContainsNickname = 4,
    ContainsEmail = 8,
}
