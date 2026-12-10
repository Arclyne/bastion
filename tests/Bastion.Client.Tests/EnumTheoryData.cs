using System;
using Xunit;

namespace Bastion.Client.Tests;

public static class EnumTheoryData
{
    public static TheoryData<TEnum> ListAllValues<TEnum>()
        where TEnum : struct, Enum
    {
        TEnum[] values = Enum.GetValues<TEnum>();
        return [.. values];
    }
}
