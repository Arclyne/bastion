using System.Collections.Generic;
using Bastion.Server.Application.Moderation;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeBannedWordRepository : IBannedWordRepository
{
    public FakeBannedWordRepository()
    {
        ChatTerms = [];
        NicknameTerms = [];
    }

    public List<string> ChatTerms { get; }

    public List<string> NicknameTerms { get; }

    public IReadOnlyList<string> ListChatTerms()
    {
        return ChatTerms;
    }

    public IReadOnlyList<string> ListNicknameTerms()
    {
        return NicknameTerms;
    }
}
