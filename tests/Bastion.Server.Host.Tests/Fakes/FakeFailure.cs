using System;

namespace Bastion.Server.Host.Tests.Fakes;

public static class FakeFailure
{
    public static void ThrowIfSet(Exception? failure)
    {
        if (failure is not null)
        {
            throw failure;
        }
    }
}
