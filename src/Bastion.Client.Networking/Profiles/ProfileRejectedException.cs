using System;
using System.Collections.Generic;

namespace Bastion.Client.Networking.Profiles;

public sealed class ProfileRejectedException : Exception
{
    public ProfileRejectedException(
        ProfileRejection rejection,
        IReadOnlyList<int> rejectedLinkPositions,
        Exception innerException)
        : base($"The profile was not saved. Rejection={rejection}", innerException)
    {
        ArgumentNullException.ThrowIfNull(rejectedLinkPositions);
        ArgumentNullException.ThrowIfNull(innerException);

        Rejection = rejection;
        RejectedLinkPositions = rejectedLinkPositions;
    }

    public ProfileRejection Rejection { get; }

    public IReadOnlyList<int> RejectedLinkPositions { get; }
}
