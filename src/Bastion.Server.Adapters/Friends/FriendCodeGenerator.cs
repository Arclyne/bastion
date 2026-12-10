using System.Security.Cryptography;
using Bastion.Domain.Friends;
using Bastion.Server.Application.Friends.Search;

namespace Bastion.Server.Adapters.Friends;

public sealed class FriendCodeGenerator : IFriendCodeGenerator
{
    public string CreateCode()
    {
        return RandomNumberGenerator.GetString(FriendCodePolicy.Alphabet, FriendCodePolicy.Length);
    }
}
