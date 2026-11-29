using Bastion.Server.Application.Friends;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeFriendCodeGenerator : IFriendCodeGenerator
{
    public const string FriendCode = "QU7K2P";

    public string CreateCode()
    {
        return FriendCode;
    }
}
