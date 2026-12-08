using System;

namespace Bastion.Server.Application.Matches.Connection;

public sealed record OpponentDisconnection(byte TurnOrder, DateTime DisconnectedAt);
