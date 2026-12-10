using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Bastion.Server.Adapters.Persistence.Tests;

public sealed class TestBastionDbContext
{
    private static readonly MethodInfo _readAllRows = typeof(TestBastionDbContext)
        .GetMethod(nameof(ReadAllRows), BindingFlags.NonPublic | BindingFlags.Static)!;

    private readonly BastionDatabase _database;

    public TestBastionDbContext(BastionDatabase database)
    {
        _database = database;
    }

    public static TheoryData<string> EntityTypeNames => ListEntityTypeNames();

    [Theory]
    [MemberData(nameof(EntityTypeNames))]
    public void Set_AnyEntityType_ReadsTheRowsOfItsTable(string entityTypeName)
    {
        using BastionDbContext context = _database.CreateContext();
        Type entityType = context.Model.FindEntityType(entityTypeName)!.ClrType;
        MethodInfo readRows = _readAllRows.MakeGenericMethod(entityType);
        object[] arguments = [context];

        Exception? exception = Record.Exception(() => readRows.Invoke(null, arguments));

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

    private static List<TEntity> ReadAllRows<TEntity>(BastionDbContext context)
        where TEntity : class
    {
        IQueryable<TEntity> allRows = context.Set<TEntity>().AsNoTracking();
        return [.. allRows];
    }
}
