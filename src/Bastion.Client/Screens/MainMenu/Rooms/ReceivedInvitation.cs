using System;
using Bastion.Client.Networking.Rooms;

namespace Bastion.Client.Screens.MainMenu.Rooms;

public sealed record ReceivedInvitation(string HostNickname, PrivateRoomOptions Options, DateTimeOffset ExpiresAt);
