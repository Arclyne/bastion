using System;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Profiles;

namespace Bastion.Client.Screens.MainMenu.Settings;

public sealed record SettingsServices
{
    public SettingsServices(IAccountSettingsClient accountSettings, ITwoFactorClient twoFactor, IProfileClient profiles)
    {
        ArgumentNullException.ThrowIfNull(accountSettings);
        ArgumentNullException.ThrowIfNull(twoFactor);
        ArgumentNullException.ThrowIfNull(profiles);

        AccountSettings = accountSettings;
        TwoFactor = twoFactor;
        Profiles = profiles;
    }

    public IAccountSettingsClient AccountSettings { get; }

    public ITwoFactorClient TwoFactor { get; }

    public IProfileClient Profiles { get; }

    public required ProfilePhotoTools PhotoTools { get; init; }
}
