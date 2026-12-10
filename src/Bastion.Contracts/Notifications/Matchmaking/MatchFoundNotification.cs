using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications.Matchmaking;

[DataContract]
public sealed class MatchFoundNotification : Notification
{
    [DataMember]
    public int MatchId { get; set; }

    [DataMember]
    public byte BoardSize { get; set; }

    [DataMember]
    public byte WallsPerPlayer { get; set; }

    [DataMember]
    public byte ClockMinutes { get; set; }

    [DataMember]
    public MatchFoundParticipant[]? Participants { get; set; }
}
