using System;
using System.Collections.Generic;
using Bastion.Domain.Accounts;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Friends.Search;
using Bastion.Server.Application.Tests.Accounts;
using Bastion.Server.Application.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Application.Tests.Friends;

public sealed class TestPlayerDirectory
{
    private const int AccountId = 4;
    private const string Nickname = "marta_muros";
    private const string FriendCode = "MA3R7T";
    private const string NicknamePrefix = "mar";
    private const string PaddedNicknamePrefix = "  mar  ";
    private const string ShortPrefix = "ma";
    private const string HyphenatedFriendCode = "ma-3r7t";
    private const string OwnerNickname = "olga_owner";
    private const string OwnerEmail = "olga@example.com";

    private static readonly PlayerIdentity _player = new(AccountId, Nickname, FriendCode);
    private static readonly PlayerIdentity[] _expectedPlayers = [_player];

    private readonly FakeAccountRepository _accountRepository = new();
    private readonly FakeFriendCodeGenerator _generator = new();

    [Fact]
    public void FindByCodeOrNickname_ShortText_ReturnsEmptyList()
    {
        _accountRepository.AddPlayerIdentity(_player);

        IReadOnlyList<PlayerIdentity> players = PlayerDirectory.FindByCodeOrNickname(_accountRepository, ShortPrefix);

        Assert.Empty(players);
    }

    [Fact]
    public void FindByCodeOrNickname_NicknamePrefix_ReturnsMatchingPlayer()
    {
        _accountRepository.AddPlayerIdentity(_player);

        IReadOnlyList<PlayerIdentity> players = PlayerDirectory.FindByCodeOrNickname(
            _accountRepository,
            NicknamePrefix);

        Assert.Equal(_expectedPlayers, players);
    }

    [Theory]
    [InlineData("rival_one", "riv")]
    [InlineData("peón_ñandú", "peó")]
    public void FindByCodeOrNickname_EnglishOrSpanishNickname_ReturnsSameNickname(string nickname, string prefix)
    {
        var player = new PlayerIdentity(AccountId, nickname, FriendCode);
        _accountRepository.AddPlayerIdentity(player);

        IReadOnlyList<PlayerIdentity> players = PlayerDirectory.FindByCodeOrNickname(_accountRepository, prefix);

        PlayerIdentity first = players[0];
        Assert.Equal(nickname, first.Nickname);
    }

    [Fact]
    public void FindByCodeOrNickname_PaddedNicknamePrefix_IgnoresSpaces()
    {
        _accountRepository.AddPlayerIdentity(_player);

        IReadOnlyList<PlayerIdentity> players = PlayerDirectory.FindByCodeOrNickname(
            _accountRepository,
            PaddedNicknamePrefix);

        Assert.Equal(_expectedPlayers, players);
    }

    [Fact]
    public void FindByCodeOrNickname_HyphenatedFriendCode_ReturnsCodeOwner()
    {
        _accountRepository.AddPlayerIdentity(_player);

        IReadOnlyList<PlayerIdentity> players = PlayerDirectory.FindByCodeOrNickname(
            _accountRepository,
            HyphenatedFriendCode);

        Assert.Equal(_expectedPlayers, players);
    }

    [Fact]
    public void DrawFreeFriendCode_FreeCode_ReturnsIt()
    {
        string friendCode = PlayerDirectory.DrawFreeFriendCode(_accountRepository, _generator);

        Assert.Equal(FakeFriendCodeGenerator.FriendCode, friendCode);
    }

    [Fact]
    public void DrawFreeFriendCode_EveryDrawTaken_ThrowsFriendCodeUnavailableException()
    {
        Account owner = AccountSampleFactory.CreatePendingWithFriendCode(
            OwnerNickname,
            OwnerEmail,
            FakeFriendCodeGenerator.FriendCode);
        _accountRepository.AddAccount(owner);

        Action drawFreeFriendCode = () => PlayerDirectory.DrawFreeFriendCode(_accountRepository, _generator);

        Assert.Throws<FriendCodeUnavailableException>(drawFreeFriendCode);
    }
}
