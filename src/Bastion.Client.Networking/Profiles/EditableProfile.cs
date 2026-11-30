using System;
using System.Collections.Generic;

namespace Bastion.Client.Networking.Profiles;

public sealed record EditableProfile
{
    public EditableProfile(byte iconId, IReadOnlyList<string> links)
    {
        ArgumentNullException.ThrowIfNull(links);

        IconId = iconId;
        Links = links;
    }

    public byte IconId { get; }

    public IReadOnlyList<string> Links { get; }

    public string PhotoId { get; init; } = string.Empty;

    public bool HasPhoto => PhotoId.Length > 0;
}
