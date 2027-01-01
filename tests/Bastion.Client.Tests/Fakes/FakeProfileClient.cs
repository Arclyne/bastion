using System;
using System.Collections.Generic;
using System.Threading;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Profiles;
using Bastion.Domain.Profiles;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeProfileClient : IProfileClient
{
    public const string DefaultPhotoId = "0123456789abcdef0123456789abcdef";

    public FakeProfileClient()
    {
        StoredProfile = new EditableProfile(ProfilePolicy.FirstIconId, []);
        var owner = new ProfileOwner(string.Empty, ProfilePolicy.FirstIconId, isGuest: false);
        var showcase = new ProfileShowcase([], []);
        ShownProfile = new PlayerProfile(owner, showcase, FriendRelationship.OwnAccount);
        RequestedNickname = string.Empty;
        ChangedPhotos = [];
        StoredPhoto = [];
    }

    public PlayerProfile ShownProfile { get; set; }

    public Exception? ProfileFailure { get; set; }

    public Exception? LateProfileFailure { get; set; }

    public string RequestedNickname { get; private set; }

    public int ProfileRequestCount { get; private set; }

    public string HeldNickname { get; set; } = string.Empty;

    public SemaphoreSlim HeldCallStarted { get; } = new(0);

    public SemaphoreSlim HeldCallRelease { get; } = new(0);

    public EditableProfile StoredProfile { get; set; }

    public Exception? LoadFailure { get; set; }

    public bool IsLoadHeld { get; set; }

    public Exception? LateLoadFailure { get; set; }

    public bool IsSaveHeld { get; set; }

    public bool IsPhotoHeld { get; set; }

    public Exception? SaveFailure { get; set; }

    public int SaveCount { get; private set; }

    public List<byte[]> ChangedPhotos { get; }

    public Exception? PhotoFailure { get; set; }

    public int RemovePhotoCount { get; private set; }

    public byte[] StoredPhoto { get; set; }

    public int PhotoRequestCount { get; private set; }

    public int EditableProfileRequestCount { get; private set; }

    public EditableProfile GetEditableProfile(string sessionToken)
    {
        EditableProfileRequestCount++;
        if (LoadFailure is not null)
        {
            throw LoadFailure;
        }

        EditableProfile profile = StoredProfile;
        HoldCall(IsLoadHeld);
        if (LateLoadFailure is not null)
        {
            throw LateLoadFailure;
        }

        return profile;
    }

    public EditableProfile SaveProfile(string sessionToken, EditableProfile profile)
    {
        SaveCount++;
        if (SaveFailure is not null)
        {
            throw SaveFailure;
        }

        HoldCall(IsSaveHeld);
        StoredProfile = profile;
        return profile;
    }

    public PlayerProfile GetProfile(string sessionToken, string nickname)
    {
        RequestedNickname = nickname;
        ProfileRequestCount++;
        if (ProfileFailure is not null)
        {
            throw ProfileFailure;
        }

        PlayerProfile profile = ShownProfile;
        bool isHeld = nickname == HeldNickname;
        HoldCall(isHeld);
        if (isHeld && LateProfileFailure is not null)
        {
            throw LateProfileFailure;
        }

        return profile;
    }

    public string ChangePhoto(string sessionToken, byte[] photo)
    {
        ThrowPhotoFailure();
        ChangedPhotos.Add(photo);
        return DefaultPhotoId;
    }

    public void RemovePhoto(string sessionToken)
    {
        ThrowPhotoFailure();
        RemovePhotoCount++;
    }

    public byte[] GetPhoto(string sessionToken, string nickname)
    {
        PhotoRequestCount++;
        byte[] photo = StoredPhoto;
        HoldCall(IsPhotoHeld);
        ThrowPhotoFailure();
        return photo;
    }

    private void HoldCall(bool isHeld)
    {
        if (isHeld)
        {
            HeldCallStarted.Release();
            HeldCallRelease.Wait();
        }
    }

    private void ThrowPhotoFailure()
    {
        if (PhotoFailure is not null)
        {
            throw PhotoFailure;
        }
    }
}
