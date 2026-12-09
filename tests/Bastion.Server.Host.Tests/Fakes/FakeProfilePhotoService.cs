using System;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Profiles;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeProfilePhotoService : IProfilePhotoService
{
    public string PhotoIdAnswer { get; set; } = string.Empty;

    public byte[] PhotoAnswer { get; set; } = [];

    public Exception? Failure { get; set; }

    public SessionAttempt ReceivedAttempt { get; private set; } = FakeConnections.NoSessionAttempt;

    public byte[] ReceivedPhoto { get; private set; } = [];

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public string ReceivedNickname { get; private set; } = string.Empty;

    public DateTime ReceivedNow { get; private set; }

    public string UploadPhoto(SessionAttempt attempt, byte[] photo)
    {
        ReceivedAttempt = attempt;
        ReceivedPhoto = photo;
        FakeFailure.ThrowIfSet(Failure);
        return PhotoIdAnswer;
    }

    public void RemovePhoto(string sessionToken, DateTime now)
    {
        RecordRequest(sessionToken, now);
    }

    public byte[] GetPhoto(string sessionToken, string nickname, DateTime now)
    {
        ReceivedNickname = nickname;
        RecordRequest(sessionToken, now);
        return PhotoAnswer;
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
