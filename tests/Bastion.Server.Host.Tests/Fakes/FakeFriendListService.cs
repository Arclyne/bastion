using System;
using Bastion.Server.Application.Friends;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeFriendListService : IFriendListService
{
    public FriendRoster RosterAnswer { get; set; } = new(string.Empty, [], DateTime.MinValue);

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public string ReceivedFriendCode { get; private set; } = string.Empty;

    public DateTime ReceivedNow { get; private set; }

    public FriendRoster ListFriends(string sessionToken, DateTime now)
    {
        RecordRequest(sessionToken, now);
        return RosterAnswer;
    }

    public void RemoveFriend(string sessionToken, string friendCode, DateTime now)
    {
        ReceivedFriendCode = friendCode;
        RecordRequest(sessionToken, now);
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
