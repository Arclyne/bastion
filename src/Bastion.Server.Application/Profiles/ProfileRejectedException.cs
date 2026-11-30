using System;
using System.Collections.Generic;

namespace Bastion.Server.Application.Profiles;

public sealed class ProfileRejectedException : Exception
{
    public ProfileRejectedException(ProfileRejection rejection, IReadOnlyList<int> rejectedLinkPositions)
        : base($"The profile was not saved. Rejection={rejection}")
    {
        ArgumentNullException.ThrowIfNull(rejectedLinkPositions);

        Rejection = rejection;
        RejectedLinkPositions = rejectedLinkPositions;
    }

    public ProfileRejection Rejection { get; }

    public IReadOnlyList<int> RejectedLinkPositions { get; }
}
