using System;
using Bastion.Domain.Accounts;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Tests.Accounts;
using Bastion.Server.Application.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Application.Tests.Friends;

public sealed class TestFriendCodeDraw
{
    private const string OwnerNickname = "olga_owner";
    private const string OwnerEmail = "olga@example.com";

    private readonly FakeAccountRepository _accounts = new FakeAccountRepository();
    private readonly FakeFriendCodeGenerator _generator = new FakeFriendCodeGenerator();

    [Fact]
    public void DrawFreeCode_FreeCode_ReturnsIt()
    {
        string friendCode = FriendCodeDraw.DrawFreeCode(_generator, _accounts);

        Assert.Equal(FakeFriendCodeGenerator.FriendCode, friendCode);
    }

    [Fact]
    public void DrawFreeCode_EveryDrawTaken_ThrowsFriendCodeUnavailableException()
    {
        Account owner = AccountSampleFactory.CreatePendingWithFriendCode(
            OwnerNickname,
            OwnerEmail,
            FakeFriendCodeGenerator.FriendCode);
        _accounts.AddAccount(owner);

        Action drawFreeCode = () => FriendCodeDraw.DrawFreeCode(_generator, _accounts);

        Assert.Throws<FriendCodeUnavailableException>(drawFreeCode);
    }
}
