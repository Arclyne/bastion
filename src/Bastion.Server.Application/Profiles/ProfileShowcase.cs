using System;
using System.Collections.Generic;

namespace Bastion.Server.Application.Profiles;

public sealed record ProfileShowcase
{
    public ProfileShowcase(IReadOnlyList<string> links, IReadOnlyList<ModeRecord> modeRecords)
    {
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(modeRecords);

        Links = links;
        ModeRecords = modeRecords;
    }

    public IReadOnlyList<string> Links { get; }

    public IReadOnlyList<ModeRecord> ModeRecords { get; }
}
