using System.Runtime.Serialization;

namespace Bastion.Contracts.Profiles;

[DataContract]
public enum HeadToHeadResult
{
    [EnumMember]
    ViewerWon,

    [EnumMember]
    ShownPlayerWon,

    [EnumMember]
    Draw,
}
