using System;
using System.ServiceModel;
using Bastion.Client.Networking.Chat;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Chat;
using Xunit;

namespace Bastion.Client.Tests.Chat;

public sealed class TestChatClient
{
    private const string SessionToken = "session-token";
    private const string MessageText = "hello";
    private const ChatRejectionReason UnknownReason = (ChatRejectionReason)99;

    private readonly FakeChatService _service = new();
    private readonly ChatClient _chatClient;

    public TestChatClient()
    {
        var channel = new FakeServiceChannel<IChatService>(_service);
        _chatClient = new ChatClient(channel, new FakeNotificationClient());
    }

    public static TheoryData<ChatRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<ChatRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void SendLobbyChatMessage_RejectedFault_ThrowsSameRejection(ChatRejectionReason reason)
    {
        var fault = new ChatMessageRejectedFault { Reason = reason };
        _service.Failure = new FaultException<ChatMessageRejectedFault>(fault);
        Action sendLobbyChatMessage = () => _chatClient.SendLobbyChatMessage(SessionToken, MessageText);

        Exception? exception = Record.Exception(sendLobbyChatMessage);

        var rejected = exception as ChatMessageRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void SendLobbyChatMessage_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new ChatMessageRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<ChatMessageRejectedFault>(fault);

        Action sendLobbyChatMessage = () => _chatClient.SendLobbyChatMessage(SessionToken, MessageText);

        Assert.Throws<ArgumentOutOfRangeException>(sendLobbyChatMessage);
    }
}
