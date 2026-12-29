using System;

namespace Bastion.Client.Networking.Accounts;

public sealed class LoggedInSession
{
    public LoggedInSession(string token, string nickname, string preferredLanguage)
    {
        ArgumentException.ThrowIfNullOrEmpty(token);
        ArgumentException.ThrowIfNullOrEmpty(nickname);
        ArgumentNullException.ThrowIfNull(preferredLanguage);

        Token = token;
        Nickname = nickname;
        PreferredLanguage = preferredLanguage;
    }

    public string Token { get; }

    public string Nickname { get; }

    public string PreferredLanguage { get; }

    public bool IsGuest { get; init; }
}
