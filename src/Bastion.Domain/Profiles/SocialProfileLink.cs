using System;

namespace Bastion.Domain.Profiles;

public sealed record SocialProfileLink
{
    internal SocialProfileLink(SocialNetwork network, string accountName, string address)
    {
        ArgumentNullException.ThrowIfNull(accountName);
        ArgumentNullException.ThrowIfNull(address);

        Network = network;
        AccountName = accountName;
        Address = address;
    }

    public SocialNetwork Network { get; }

    public string AccountName { get; }

    public string Address { get; }

    public bool HasAccountName => AccountName.Length > 0;
}
