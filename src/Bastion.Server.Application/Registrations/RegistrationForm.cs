using System;

namespace Bastion.Server.Application.Registrations;

public sealed class RegistrationForm
{
    public required string Nickname { get; init; }

    public required string Email { get; init; }

    public required string Password { get; init; }

    public required DateOnly BirthDate { get; init; }

    public required string PreferredLanguage { get; init; }

    public required string TermsVersion { get; init; }

    public required string TermsLanguage { get; init; }
}
