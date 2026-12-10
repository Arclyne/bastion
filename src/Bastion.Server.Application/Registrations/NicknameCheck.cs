using System;
using System.Collections.Generic;

namespace Bastion.Server.Application.Registrations;

public sealed record NicknameCheck
{
    public NicknameCheck(NicknameAvailability availability, IReadOnlyList<string> suggestions)
    {
        ArgumentNullException.ThrowIfNull(suggestions);

        Availability = availability;
        Suggestions = suggestions;
    }

    public NicknameAvailability Availability { get; }

    public IReadOnlyList<string> Suggestions { get; }
}
