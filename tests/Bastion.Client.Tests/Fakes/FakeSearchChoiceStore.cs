using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Screens.MainMenu;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeSearchChoiceStore : ISearchChoiceStore
{
    public FakeSearchChoiceStore()
    {
        StoredChoice = RankedModes.DefaultChoice;
    }

    public RankedSearchChoice StoredChoice { get; set; }

    public int SaveCount { get; private set; }

    public RankedSearchChoice LoadChoice()
    {
        return StoredChoice;
    }

    public void SaveChoice(RankedSearchChoice choice)
    {
        StoredChoice = choice;
        SaveCount++;
    }
}
