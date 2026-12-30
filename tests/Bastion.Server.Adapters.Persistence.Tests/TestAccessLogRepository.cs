using System;
using System.Collections.Generic;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Xunit;

namespace Bastion.Server.Adapters.Persistence.Tests;

public sealed class TestAccessLogRepository
{
    private const string GuestNickname = "Guest#7";
    private const string InsideTheWindowAddress = "10.1.0.1";
    private const string WindowStartAddress = "10.1.0.2";
    private const string RegisteredLoginAddress = "10.1.0.3";
    private const string BusyAddress = "10.1.0.4";
    private const string QuietAddress = "10.1.0.5";
    private const int MinutesInsideTheWindow = 1;

    private static readonly DateTime _windowStart = new(2026, 12, 30, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _insideTheWindow = _windowStart.AddMinutes(MinutesInsideTheWindow);

    private readonly BastionDatabase _database;

    public TestAccessLogRepository(BastionDatabase database)
    {
        _database = database;
    }

    [Fact]
    public void ListGuestEntryTimesAfter_EntryInsideTheWindow_ReturnsItsTime()
    {
        SaveAccessLog(AccessLogResult.GuestCreated, InsideTheWindowAddress, _insideTheWindow);

        IReadOnlyList<DateTime> entryTimes = ListGuestEntryTimes(InsideTheWindowAddress);

        Assert.Equal([_insideTheWindow], entryTimes);
    }

    [Fact]
    public void ListGuestEntryTimesAfter_EntryAtTheWindowStart_LeavesItOut()
    {
        SaveAccessLog(AccessLogResult.GuestCreated, WindowStartAddress, _windowStart);

        IReadOnlyList<DateTime> entryTimes = ListGuestEntryTimes(WindowStartAddress);

        Assert.Empty(entryTimes);
    }

    [Fact]
    public void ListGuestEntryTimesAfter_RegisteredLogin_LeavesItOut()
    {
        SaveAccessLog(AccessLogResult.LoginSucceeded, RegisteredLoginAddress, _insideTheWindow);

        IReadOnlyList<DateTime> entryTimes = ListGuestEntryTimes(RegisteredLoginAddress);

        Assert.Empty(entryTimes);
    }

    [Fact]
    public void ListGuestEntryTimesAfter_EntryFromAnotherAddress_LeavesItOut()
    {
        SaveAccessLog(AccessLogResult.GuestCreated, BusyAddress, _insideTheWindow);

        IReadOnlyList<DateTime> entryTimes = ListGuestEntryTimes(QuietAddress);

        Assert.Empty(entryTimes);
    }

    private void SaveAccessLog(AccessLogResult result, string ipAddress, DateTime occurredAt)
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        var connection = new ClientConnection(ipAddress, "device-1", "0.2.0");
        var attempt = new AccessAttempt(GuestNickname, connection, occurredAt);
        unitOfWork.AccessLogs.Add(new AccessLog(result, attempt, accountId: null));
        unitOfWork.SaveChanges();
    }

    private IReadOnlyList<DateTime> ListGuestEntryTimes(string ipAddress)
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        return unitOfWork.AccessLogs.ListGuestEntryTimesAfter(ipAddress, _windowStart);
    }
}
