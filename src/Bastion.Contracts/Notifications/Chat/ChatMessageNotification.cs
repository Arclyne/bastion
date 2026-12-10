using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications.Chat;

[DataContract]
public sealed class ChatMessageNotification : Notification
{
    [DataMember]
    public long MessageId { get; set; }

    [DataMember]
    public string? SenderNickname { get; set; }

    [DataMember]
    public string? Text { get; set; }
}
