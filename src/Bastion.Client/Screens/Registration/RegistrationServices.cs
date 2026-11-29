using System;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Registrations;

namespace Bastion.Client.Screens.Registration;

public sealed record RegistrationServices
{
    public RegistrationServices(
        ILanguageService languages,
        IRegistrationClient registrations,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(registrations);
        ArgumentNullException.ThrowIfNull(timeProvider);

        Languages = languages;
        Registrations = registrations;
        TimeProvider = timeProvider;
    }

    public ILanguageService Languages { get; }

    public IRegistrationClient Registrations { get; }

    public TimeProvider TimeProvider { get; }
}
