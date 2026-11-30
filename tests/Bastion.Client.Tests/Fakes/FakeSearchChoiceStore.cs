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

    public string LoadedNickname { get; private set; } = string.Empty;

    public string SavedNickname { get; private set; } = string.Empty;

    public RankedSearchChoice LoadChoice(string nickname)
    {
        LoadedNickname = nickname;
        return StoredChoice;
    }

    public void SaveChoice(string nickname, RankedSearchChoice choice)
    {
        SavedNickname = nickname;
        StoredChoice = choice;
        SaveCount++;
    }
}
