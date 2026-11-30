using System.Collections.Generic;
using Bastion.Domain.Moderation;
using Bastion.Server.Application.Moderation;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeModerationLogRepository : IModerationLogRepository
{
    private readonly List<ModerationLogEntry> _entries;

    public FakeModerationLogRepository()
    {
        _entries = [];
    }

    public IReadOnlyList<ModerationLogEntry> Entries => _entries;

    public void Add(ModerationLogEntry entry)
    {
        _entries.Add(entry);
    }
}
