using System.Collections.Generic;
using Bastion.Server.Application.Matches.Moves;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed record NotifiedPawnMove(
    IReadOnlyCollection<int> RecipientAccountIds,
    PawnMoveNotice Notice);
