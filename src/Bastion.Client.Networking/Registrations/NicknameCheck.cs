using System.Collections.Generic;

namespace Bastion.Client.Networking.Registrations;

public sealed record NicknameCheck
{
    public required NicknameAvailability Availability { get; init; }

    public required IReadOnlyList<string> Suggestions { get; init; }
}
