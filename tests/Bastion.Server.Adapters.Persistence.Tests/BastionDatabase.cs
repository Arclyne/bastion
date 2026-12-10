using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Bastion.Domain.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Xunit;

[assembly: AssemblyFixture(typeof(Bastion.Server.Adapters.Persistence.Tests.BastionDatabase))]

namespace Bastion.Server.Adapters.Persistence.Tests;

public sealed partial class BastionDatabase : IAsyncLifetime
{
    private const string ServerImage = "mcr.microsoft.com/mssql/server:2022-CU14-ubuntu-22.04";
    private const string DatabaseName = "Bastion";
    private const string ServerLogin = "BastionServerConnection";
    private const string PasswordVariable = "$(BastionServerPassword)";
    private const string ScriptFolder = "database";
    private const string ScriptPattern = "*.sql";
    private const string RequiredCharacterClasses = "aA1!";
    private const int PasswordRandomBytes = 16;
    private const int TwoFactorKeyBytes = 32;
    private const int ScriptTimeoutSeconds = 120;
    private const string NotStartedMessage = "The database container has not started yet.";

    private readonly MsSqlContainer _container = new MsSqlBuilder(ServerImage).Build();
    private string? _connectionString;
    private byte[]? _twoFactorKey;
    private ServiceProvider? _services;
    private IDbContextFactory<BastionDbContext>? _contextFactory;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        string serverPassword = CreateServerPassword();
        await RunScriptsAsync(serverPassword);
        _connectionString = BuildServerConnectionString(serverPassword);
        _twoFactorKey = RandomNumberGenerator.GetBytes(TwoFactorKeyBytes);
        _services = CreateAdapterServices().BuildServiceProvider();
        _contextFactory = _services.GetRequiredService<IDbContextFactory<BastionDbContext>>();
    }

    public IServiceCollection CreateAdapterServices()
    {
        if (_connectionString is null || _twoFactorKey is null)
        {
            throw new InvalidOperationException(NotStartedMessage);
        }

        return new ServiceCollection().AddBastionAdapters(_connectionString, _twoFactorKey);
    }

    public BastionDbContext CreateContext()
    {
        if (_contextFactory is null)
        {
            throw new InvalidOperationException(NotStartedMessage);
        }

        return _contextFactory.CreateDbContext();
    }

    public int SaveAccount(Account account)
    {
        using BastionDbContext context = CreateContext();
        context.Accounts.Add(account);
        context.SaveChanges();
        return account.AccountId;
    }

    public async ValueTask DisposeAsync()
    {
        if (_services is not null)
        {
            await _services.DisposeAsync();
        }

        await _container.DisposeAsync();
    }

    private static string CreateServerPassword()
    {
        byte[] randomBytes = RandomNumberGenerator.GetBytes(PasswordRandomBytes);
        return Convert.ToHexString(randomBytes) + RequiredCharacterClasses;
    }

    private static string[] ListScriptsInOrder()
    {
        string scriptFolder = Path.Combine(AppContext.BaseDirectory, ScriptFolder);
        string[] scripts = Directory.GetFiles(scriptFolder, ScriptPattern);
        Array.Sort(scripts, StringComparer.Ordinal);
        return scripts;
    }

    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex BatchSeparator();

    private async Task RunScriptsAsync(string serverPassword)
    {
        await using var connection = new SqlConnection(_container.GetConnectionString());
        await connection.OpenAsync();
        foreach (string scriptPath in ListScriptsInOrder())
        {
            string script = await File.ReadAllTextAsync(scriptPath);
            string resolvedScript = script.Replace(PasswordVariable, serverPassword, StringComparison.Ordinal);
            foreach (string batch in BatchSeparator().Split(resolvedScript))
            {
                await RunBatchAsync(connection, batch);
            }
        }
    }

    private static async Task RunBatchAsync(SqlConnection connection, string batch)
    {
        if (string.IsNullOrWhiteSpace(batch))
        {
            return;
        }

        await using SqlCommand command = connection.CreateCommand();
        command.CommandText = batch;
        command.CommandTimeout = ScriptTimeoutSeconds;
        await command.ExecuteNonQueryAsync();
    }

    private string BuildServerConnectionString(string serverPassword)
    {
        var builder = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            UserID = ServerLogin,
            Password = serverPassword,
            InitialCatalog = DatabaseName,
        };
        return builder.ConnectionString;
    }
}
