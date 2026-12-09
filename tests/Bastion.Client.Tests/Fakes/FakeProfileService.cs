using System;
using Bastion.Contracts.Profiles;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeProfileService : IProfileService
{
    public Exception? Failure { get; set; }

    public ProfileContent GetEditableProfile(string? sessionToken)
    {
        ThrowFailureIfSet();
        return new ProfileContent();
    }

    public ProfileContent SaveProfile(string? sessionToken, ProfileContent? profile)
    {
        ThrowFailureIfSet();
        return new ProfileContent();
    }

    public PlayerProfileCard GetProfile(string? sessionToken, string? nickname)
    {
        ThrowFailureIfSet();
        return new PlayerProfileCard();
    }

    public string UploadPhoto(string? sessionToken, byte[]? photo)
    {
        ThrowFailureIfSet();
        return string.Empty;
    }

    public void RemovePhoto(string? sessionToken)
    {
        ThrowFailureIfSet();
    }

    public byte[] GetPhoto(string? sessionToken, string? nickname)
    {
        ThrowFailureIfSet();
        return [];
    }

    private void ThrowFailureIfSet()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
