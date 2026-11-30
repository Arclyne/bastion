using System;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Profiles;
using Bastion.Domain.Profiles;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeProfileClient : IProfileClient
{
    public FakeProfileClient()
    {
        StoredProfile = new EditableProfile(ProfilePolicy.FirstIconId, []);
        var owner = new ProfileOwner(string.Empty, ProfilePolicy.FirstIconId, isGuest: false);
        var showcase = new ProfileShowcase([], []);
        ShownProfile = new PlayerProfile(owner, showcase, FriendRelationship.OwnAccount);
        RequestedNickname = string.Empty;
    }

    public PlayerProfile ShownProfile { get; set; }

    public Exception? ProfileFailure { get; set; }

    public string RequestedNickname { get; private set; }

    public EditableProfile StoredProfile { get; set; }

    public Exception? LoadFailure { get; set; }

    public Exception? SaveFailure { get; set; }

    public int SaveCount { get; private set; }

    public EditableProfile GetEditableProfile(string sessionToken)
    {
        if (LoadFailure is not null)
        {
            throw LoadFailure;
        }

        return StoredProfile;
    }

    public EditableProfile SaveProfile(string sessionToken, EditableProfile profile)
    {
        SaveCount++;
        if (SaveFailure is not null)
        {
            throw SaveFailure;
        }

        StoredProfile = profile;
        return profile;
    }

    public PlayerProfile GetProfile(string sessionToken, string nickname)
    {
        RequestedNickname = nickname;
        if (ProfileFailure is not null)
        {
            throw ProfileFailure;
        }

        return ShownProfile;
    }
}
