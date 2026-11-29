using System.Collections.Generic;

namespace Bastion.Client.Networking.Registrations;

public sealed record RegistrationRejection
{
    public required RegistrationProblem Problem { get; init; }

    public required IReadOnlyList<AnswerField> RejectedFields { get; init; }

    public required IReadOnlyList<string> NicknameSuggestions { get; init; }

    public required string CurrentTermsVersion { get; init; }
}
