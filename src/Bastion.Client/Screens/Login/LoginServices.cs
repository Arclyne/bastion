using System;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;

namespace Bastion.Client.Screens.Login;

public sealed record LoginServices
{
    public LoginServices(ILanguageService languages, IAccountClient accounts)
    {
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(accounts);

        Languages = languages;
        Accounts = accounts;
    }

    public ILanguageService Languages { get; }

    public IAccountClient Accounts { get; }
}
