using System;
using Bastion.Client.Networking.Friends;

namespace Bastion.Client.Networking.Profiles;

public sealed record PlayerProfile
{
    public PlayerProfile(ProfileOwner owner, ProfileShowcase showcase, FriendRelationship relationship)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(showcase);

        Owner = owner;
        Showcase = showcase;
        Relationship = relationship;
    }

    public ProfileOwner Owner { get; }

    public ProfileShowcase Showcase { get; }

    public FriendRelationship Relationship { get; }

    public SharedRecord SharedRecord { get; init; } = SharedRecord.Empty;
}
