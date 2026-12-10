using System;
using Bastion.Contracts.Profiles;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeProfileService : IProfileService
{
    public FakeProfileService()
    {
        ContentAnswer = new ProfileContent();
        CardAnswer = new PlayerProfileCard();
        PhotoIdAnswer = string.Empty;
        PhotoAnswer = [];
    }

    public ProfileContent ContentAnswer { get; set; }

    public PlayerProfileCard CardAnswer { get; set; }

    public string PhotoIdAnswer { get; set; }

    public byte[] PhotoAnswer { get; set; }

    public Exception? Failure { get; set; }

    public string? ReceivedOperation { get; private set; }

    public string? ReceivedSessionToken { get; private set; }

    public ProfileContent? ReceivedContent { get; private set; }

    public string? ReceivedNickname { get; private set; }

    public byte[]? ReceivedPhoto { get; private set; }

    public ProfileContent GetEditableProfile(string? sessionToken)
    {
        Receive(nameof(GetEditableProfile), sessionToken);
        return ContentAnswer;
    }

    public ProfileContent SaveProfile(string? sessionToken, ProfileContent? profile)
    {
        ReceivedContent = profile;
        Receive(nameof(SaveProfile), sessionToken);
        return ContentAnswer;
    }

    public PlayerProfileCard GetProfile(string? sessionToken, string? nickname)
    {
        ReceivedNickname = nickname;
        Receive(nameof(GetProfile), sessionToken);
        return CardAnswer;
    }

    public string UploadPhoto(string? sessionToken, byte[]? photo)
    {
        ReceivedPhoto = photo;
        Receive(nameof(UploadPhoto), sessionToken);
        return PhotoIdAnswer;
    }

    public void RemovePhoto(string? sessionToken)
    {
        Receive(nameof(RemovePhoto), sessionToken);
    }

    public byte[] GetPhoto(string? sessionToken, string? nickname)
    {
        ReceivedNickname = nickname;
        Receive(nameof(GetPhoto), sessionToken);
        return PhotoAnswer;
    }

    private void Receive(string operation, string? sessionToken)
    {
        ReceivedOperation = operation;
        ReceivedSessionToken = sessionToken;
        FakeFailure.ThrowIfSet(Failure);
    }
}
