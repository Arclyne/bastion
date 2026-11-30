namespace Bastion.Client.Networking.Profiles;

public sealed record HeadToHead
{
    public HeadToHead(int viewerWins, int shownPlayerWins, int draws)
    {
        ViewerWins = viewerWins;
        ShownPlayerWins = shownPlayerWins;
        Draws = draws;
    }

    public int ViewerWins { get; }

    public int ShownPlayerWins { get; }

    public int Draws { get; }
}
