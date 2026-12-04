using System.Collections.Generic;
using Bastion.Server.Application.Matches;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed record NotifiedPawnMove(
    IReadOnlyCollection<int> RecipientAccountIds,
    PawnMoveNotice Notice);
