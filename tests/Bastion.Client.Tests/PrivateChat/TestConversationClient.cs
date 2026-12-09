using System;
using System.ServiceModel;
using Bastion.Client.Networking.Chat;
using Bastion.Client.Networking.PrivateChat;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Chat;
using Bastion.Contracts.PrivateChat;
using Xunit;

namespace Bastion.Client.Tests.PrivateChat;

public sealed class TestConversationClient
{
    private const string SessionToken = "guest-session-token";
    private const string PartnerFriendCode = "MA3R7T";
    private const string MessageText = "hello";
    private const ChatRejectionReason UnknownReason = (ChatRejectionReason)99;

    private readonly FakeConversationService _service = new();
    private readonly ConversationClient _conversationClient;

    public TestConversationClient()
    {
        var channel = new FakeServiceChannel<IConversationService>(_service);
        _conversationClient = new ConversationClient(channel);
    }

    public static TheoryData<ChatRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<ChatRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void SendMessage_RejectedFault_ThrowsSameRejection(ChatRejectionReason reason)
    {
        var fault = new ChatMessageRejectedFault { Reason = reason };
        _service.Failure = new FaultException<ChatMessageRejectedFault>(fault);
        Action sendMessage = () => _conversationClient.SendMessage(SessionToken, PartnerFriendCode, MessageText);

        Exception? exception = Record.Exception(sendMessage);

        var rejected = exception as ChatMessageRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void SendMessage_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new ChatMessageRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<ChatMessageRejectedFault>(fault);

        Action sendMessage = () => _conversationClient.SendMessage(SessionToken, PartnerFriendCode, MessageText);

        Assert.Throws<ArgumentOutOfRangeException>(sendMessage);
    }

    [Fact]
    public void ListConversations_ChannelForbiddenFault_ThrowsChatChannelForbiddenException()
    {
        _service.Failure = CreateChannelForbiddenFault();

        Action listConversations = () => _conversationClient.ListConversations(SessionToken);

        Assert.Throws<ChatChannelForbiddenException>(listConversations);
    }

    [Fact]
    public void OpenConversation_ChannelForbiddenFault_ThrowsChatChannelForbiddenException()
    {
        _service.Failure = CreateChannelForbiddenFault();

        Action openConversation = () => _conversationClient.OpenConversation(SessionToken, PartnerFriendCode);

        Assert.Throws<ChatChannelForbiddenException>(openConversation);
    }

    [Fact]
    public void SendMessage_ChannelForbiddenFault_ThrowsChatChannelForbiddenException()
    {
        _service.Failure = CreateChannelForbiddenFault();

        Action sendMessage = () => _conversationClient.SendMessage(SessionToken, PartnerFriendCode, MessageText);

        Assert.Throws<ChatChannelForbiddenException>(sendMessage);
    }

    [Fact]
    public void MarkConversationRead_ChannelForbiddenFault_ThrowsChatChannelForbiddenException()
    {
        _service.Failure = CreateChannelForbiddenFault();

        Action markConversationRead = () => _conversationClient.MarkConversationRead(SessionToken, PartnerFriendCode);

        Assert.Throws<ChatChannelForbiddenException>(markConversationRead);
    }

    private static FaultException<ChatChannelForbiddenFault> CreateChannelForbiddenFault()
    {
        var fault = new ChatChannelForbiddenFault();
        return new FaultException<ChatChannelForbiddenFault>(fault);
    }
}
