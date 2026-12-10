using System;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Host.Tests.Fakes;

public static class FakeChatLines
{
    private const long NoMessageId = 0;
    private const int NoAccountId = 0;

    public static readonly PostedChatLine NoPostedLine = new(
        NoMessageId,
        new ChatLine(new ConnectedPlayer(NoAccountId, string.Empty), string.Empty, DateTime.MinValue));
}
