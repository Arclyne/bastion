using System;

namespace Bastion.Server.Application.Matchmaking.Pool;

public sealed record PresenceRequest(int AccountId, DateTime Deadline);
