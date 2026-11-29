using System;
using System.Collections.Generic;

namespace Bastion.Server.Application.Registrations;

public sealed record RegistrationRejection
{
    public RegistrationRejection(
        RegistrationProblem problem,
        IReadOnlyList<RegistrationField> rejectedFields,
        IReadOnlyList<string> nicknameSuggestions)
    {
        ArgumentNullException.ThrowIfNull(rejectedFields);
        ArgumentNullException.ThrowIfNull(nicknameSuggestions);

        Problem = problem;
        RejectedFields = rejectedFields;
        NicknameSuggestions = nicknameSuggestions;
    }

    public RegistrationProblem Problem { get; }

    public IReadOnlyList<RegistrationField> RejectedFields { get; }

    public IReadOnlyList<string> NicknameSuggestions { get; }
}
