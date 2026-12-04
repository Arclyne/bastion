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
        UploadedPhotos = [];
        StoredPhoto = [];
    }

    public PlayerProfile ShownProfile { get; set; }

    public Exception? ProfileFailure { get; set; }

    public string RequestedNickname { get; private set; }

    public string HeldNickname { get; set; } = string.Empty;

    public SemaphoreSlim HeldCallStarted { get; } = new(0);

    public SemaphoreSlim HeldCallRelease { get; } = new(0);

    public EditableProfile StoredProfile { get; set; }

    public Exception? LoadFailure { get; set; }

    public Exception? SaveFailure { get; set; }

    public int SaveCount { get; private set; }

    public List<byte[]> UploadedPhotos { get; }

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

        PlayerProfile profile = ShownProfile;
        if (nickname == HeldNickname)
        {
            HeldCallStarted.Release();
            HeldCallRelease.Wait();
        }

        return profile;
    }

    public string UploadPhoto(string sessionToken, byte[] photo)
    {
        ThrowPhotoFailure();
        UploadedPhotos.Add(photo);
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
        ThrowPhotoFailure();
        return StoredPhoto;
    }

    private void ThrowPhotoFailure()
    {
        if (PhotoFailure is not null)
        {
            throw PhotoFailure;
        }
    }
}
