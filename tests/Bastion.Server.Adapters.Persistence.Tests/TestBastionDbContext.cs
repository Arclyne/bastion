using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Bastion.Server.Adapters.Persistence.Tests;

public sealed class TestBastionDbContext
{
    private static readonly MethodInfo _readNoRows = typeof(TestBastionDbContext)
        .GetMethod(nameof(ReadNoRows), BindingFlags.NonPublic | BindingFlags.Static)!;

    private readonly BastionDatabase _database;

    public TestBastionDbContext(BastionDatabase database)
    {
        _database = database;
    }

    public static TheoryData<string> EntityTypeNames => ListEntityTypeNames();

    [Theory]
    [MemberData(nameof(EntityTypeNames))]
    public void Set_AnyEntityType_SelectsOnlyExistingColumns(string entityTypeName)
    {
        using BastionDbContext context = _database.CreateContext();
        Type entityType = context.Model.FindEntityType(entityTypeName)!.ClrType;
        MethodInfo readRows = _readNoRows.MakeGenericMethod(entityType);

        Exception? exception = Record.Exception(() => readRows.Invoke(null, [context]));

        Assert.Null(exception);
    }

    private static TheoryData<string> ListEntityTypeNames()
    {
        DbContextOptions<BastionDbContext> options = new DbContextOptionsBuilder<BastionDbContext>()
            .UseSqlServer()
            .Options;
        using var context = new BastionDbContext(options);
        IEnumerable<string> names = context.Model
            .GetEntityTypes()
            .Where(entityType => !entityType.IsOwned())
            .Select(entityType => entityType.Name);
        return [.. names];
    }

    private static List<TEntity> ReadNoRows<TEntity>(BastionDbContext context)
        where TEntity : class
    {
        IQueryable<TEntity> noRows = context.Set<TEntity>()
            .AsNoTracking()
            .Take(0);
        return [.. noRows];
    }
}
