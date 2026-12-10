using Bastion.Server.Application.Friends.Search;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeFriendCodeGenerator : IFriendCodeGenerator
{
    public const string FriendCode = "QU7K2P";

    public FakeFriendCodeGenerator()
    {
        NextCode = FriendCode;
    }

    public string NextCode { get; set; }

    public string CreateCode()
    {
        return NextCode;
    }
}
