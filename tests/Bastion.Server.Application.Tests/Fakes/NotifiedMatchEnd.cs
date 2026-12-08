using System.Collections.Generic;
using Bastion.Server.Application.Matches.Closure;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed record NotifiedMatchEnd(IReadOnlyCollection<int> RecipientAccountIds, MatchEndNotice Notice);
