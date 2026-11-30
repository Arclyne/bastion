using System;

namespace Bastion.Domain.Profiles;

public class SocialLink
{
    public SocialLink(int accountId, byte position, string url)
        : this()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentOutOfRangeException.ThrowIfLessThan(position, ProfilePolicy.FirstLinkPosition);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(position, ProfilePolicy.MaximumLinkCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(url.Length, ProfilePolicy.MaximumLinkLength, nameof(url));

        AccountId = accountId;
        Position = position;
        Url = url;
    }

    private SocialLink()
    {
        Url = string.Empty;
    }

    public int SocialLinkId { get; private set; }

    public int AccountId { get; private set; }

    public byte Position { get; private set; }

    public string Url { get; private set; }
}
