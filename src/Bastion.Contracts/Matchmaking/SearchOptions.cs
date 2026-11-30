using System.Runtime.Serialization;

namespace Bastion.Contracts.Matchmaking;

[DataContract]
public sealed class SearchOptions
{
    [DataMember]
    public SearchGameMode GameMode { get; set; }

    [DataMember]
    public byte ClockMinutes { get; set; }
}
