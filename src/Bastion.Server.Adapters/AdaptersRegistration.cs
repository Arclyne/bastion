using System;
using Bastion.Server.Adapters.Matchmaking;
using Bastion.Server.Adapters.Persistence;
using Bastion.Server.Adapters.Persistence.Repositories;
using Bastion.Server.Adapters.Rooms;
using Bastion.Server.Adapters.Security;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Adapters;

public static class AdaptersRegistration
{
    public static IServiceCollection AddBastionAdapters(
        this IServiceCollection services,
        string connectionString,
        byte[] twoFactorKey)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(twoFactorKey);

        services.AddDbContextFactory<BastionDbContext>(options => options.UseSqlServer(connectionString, KeepDatabaseErrorsAsDbException));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IMatchRepository, MatchRepository>();
        services.AddSingleton<IRoomRepository, RoomRepository>();
        services.AddSingleton<IRoomCodeGenerator, RoomCodeGenerator>();
        services.AddSingleton<ITurnOrderShuffler, TurnOrderShuffler>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ISessionTokenGenerator, SessionTokenGenerator>();
        var secretProtector = new AesGcmSecretProtector(twoFactorKey);
        var twoFactorProvider = new TotpTwoFactorProvider(secretProtector);
        services.AddSingleton<ITwoFactorProvider>(twoFactorProvider);
        return services;
    }

    private static void KeepDatabaseErrorsAsDbException(SqlServerDbContextOptionsBuilder sqlServer)
    {
        sqlServer.ExecutionStrategy(dependencies => new NonRetryingExecutionStrategy(dependencies));
    }
}
