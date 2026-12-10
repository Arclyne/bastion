using System;

namespace Bastion.Domain.Matches.Moves;

public sealed record MoveTiming(int TimeSpentMilliseconds, DateTime PlayedAt);
