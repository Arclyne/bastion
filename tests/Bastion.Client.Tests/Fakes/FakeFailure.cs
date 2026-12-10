using System;

namespace Bastion.Client.Tests.Fakes;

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
