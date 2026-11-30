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

    private readonly FakeConversationService _service = new FakeConversationService();
    private readonly ConversationClient _conversationClient;

    public TestConversationClient()
    {
        var channel = new FakeServiceChannel<IConversationService>(_service);
        _conversationClient = new ConversationClient(channel);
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
