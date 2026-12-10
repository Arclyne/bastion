using System;
using System.Reflection;
using Bastion.Domain.Chat;

namespace Bastion.Server.Host.Tests.Fakes;

public static class FakeMessages
{
    public static Message CreateStoredPrivate(long messageId, MessageRoute route, string text, DateTime sentAt)
    {
        var message = Message.CreatePrivate(route, text, sentAt);
        PropertyInfo? idProperty = typeof(Message).GetProperty(nameof(Message.MessageId));
        idProperty?.SetValue(message, messageId);
        return message;
    }
}
