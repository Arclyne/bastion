using System;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Profiles;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeProfileQueryService : IProfileQueryService
{
    private const byte NoIconId = 0;

    public PlayerProfile ProfileAnswer { get; set; } = new(
        new ProfileOwner(string.Empty, NoIconId, isGuest: false),
        new ProfileShowcase([], []),
        FriendRelationship.None);

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public string ReceivedNickname { get; private set; } = string.Empty;

    public DateTime ReceivedNow { get; private set; }

    public PlayerProfile GetProfile(string sessionToken, string nickname, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNickname = nickname;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
        return ProfileAnswer;
    }
}
