using Bastion.Domain.GameModes;

namespace Bastion.Server.Application.Ranking;

public sealed record RankingSelection(GameModeCode GameModeCode, RankingScope Scope, int PageIndex);
