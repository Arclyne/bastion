using Bastion.Domain.Matches;

namespace Bastion.Domain.Statistics;

public sealed record EloDuel
{
    public EloDuel(short rivalElo, ParticipationResult result)
    {
        RivalElo = rivalElo;
        Result = result;
    }

    public short RivalElo { get; }

    public ParticipationResult Result { get; }
}
