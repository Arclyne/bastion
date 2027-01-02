using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Sessions;
using Bastion.Server.Adapters.Persistence.Tests;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matches.Draws;
using Bastion.Server.Application.Matches.Moves;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Security;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Bastion.Server.Integration.Tests.Matches;

public sealed class MatchFlowServer : IDisposable
{
    private const int PasswordRandomBytes = 12;
    private const string IpAddress = "127.0.0.1";
    private const string DeviceFingerprint = "integration-test-device";
    private const string ClientVersion = "1.0.0";

    private static readonly string _password = Convert.ToHexString(RandomNumberGenerator.GetBytes(PasswordRandomBytes));

    private readonly BastionDatabase _database;
    private readonly ServiceProvider _services;

    public MatchFlowServer(BastionDatabase database)
    {
        _database = database;
        IMatchmakingNotifier matchmakingNotifier = Substitute.For<IMatchmakingNotifier>();
        matchmakingNotifier.HasNotificationChannel(Arg.Any<int>()).Returns(true);
        IPlayingDevice playingDevice = Substitute.For<IPlayingDevice>();
        playingDevice.IsConnected(Arg.Any<PlayerSession>()).Returns(true);
        _services = database.CreateAdapterServices()
            .AddBastionApplication()
            .AddSingleton(TimeProvider.System)
            .AddSingleton(matchmakingNotifier)
            .AddSingleton(playingDevice)
            .AddSingleton(Substitute.For<IMatchMoveNotifier>())
            .AddSingleton(Substitute.For<IMatchDrawNotifier>())
            .AddSingleton(Substitute.For<IMatchEndNotifier>())
            .AddSingleton(Substitute.For<IRoomNotifier>())
            .AddSingleton(Substitute.For<ISessionChannelCloser>())
            .AddSingleton(Substitute.For<IVerificationCodeGenerator>())
            .AddSingleton(Substitute.For<IVerificationEmailSender>())
            .BuildServiceProvider();
    }

    public void Use<TService>(Action<TService> action)
        where TService : notnull
    {
        using IServiceScope scope = _services.CreateScope();
        action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public TResult Ask<TService, TResult>(Func<TService, TResult> query)
        where TService : notnull
    {
        using IServiceScope scope = _services.CreateScope();
        return query(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public SignedInPlayer SignInNewPlayer(DateTime now)
    {
        Account account = AccountSampleFactory.Create();
        account.Activate();
        HashedPassword hashedPassword = Ask<IPasswordHasher, HashedPassword>(hasher => hasher.HashNewPassword(_password));
        account.ChangePassword(hashedPassword.Hash, hashedPassword.Salt);
        int accountId = _database.SaveAccount(account);
        var connection = new ClientConnection(IpAddress, DeviceFingerprint, ClientVersion);
        var attempt = new AccessAttempt(account.Nickname, connection, now);
        LoggedInPlayer loggedInPlayer = Ask<ILoginService, LoggedInPlayer>(login => login.LogIn(attempt, _password));
        return new SignedInPlayer(accountId, loggedInPlayer.SessionToken);
    }

    public int FindUnfinishedMatchId(SignedInPlayer player)
    {
        return Ask<IMatchRepository, int>(matches => matches.FindUnfinishedMatchId(player.AccountId).GetValue());
    }

    public Match FindMatch(int matchId)
    {
        return Ask<IMatchRepository, Match>(matches => matches.FindMatch(matchId).GetValue());
    }

    public IReadOnlyList<SignedInPlayer> ListInTurnOrder(int matchId, IReadOnlyCollection<SignedInPlayer> players)
    {
        return FindMatch(matchId).Participations
            .OrderBy(participation => participation.TurnOrder)
            .Select(participation => players.Single(player => player.AccountId == participation.AccountId))
            .ToList();
    }

    public short FindElo(SignedInPlayer player, GameModeCode gameModeCode)
    {
        return Ask<IMatchRepository, short>(matches => matches.FindEloRating(player.AccountId, gameModeCode).GetValue());
    }

    public void Dispose()
    {
        _services.Dispose();
    }
}
