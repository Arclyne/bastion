using System;

namespace Bastion.Server.Host.Tests.Fakes;

public static class FakeUnsupportedCall
{
    public static NotSupportedException Create(string memberName)
    {
        return new NotSupportedException($"The fake does not answer this call. Member={memberName}");
    }
}
