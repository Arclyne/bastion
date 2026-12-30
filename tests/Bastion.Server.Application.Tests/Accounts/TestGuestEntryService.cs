using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Guests;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Friends.Search;
using Bastion.Server.Application.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Application.Tests.Accounts;

public sealed class TestGuestEntryService
{
    private const int GuestNumber = 4821;
    private const string GuestNickname = "Guest#4821";
    private const string NextGuestNickname = "Guest#4822";
    private const string OtherFriendCode = "ZT8M3W";
    private const string OwnerNickname = "olga_owner";
    private const string OwnerEmail = "olga@example.com";
    private const string OtherIpAddress = "10.0.0.99";
    private const int EntriesBelowLimit = GuestPolicy.MaximumEntriesPerAddress - 1;
    private const int MinutesSinceOldestEntry = 10;
    private const int MinutesSinceRecentEntries = 2;
    private const int MinutesSinceEntryPastTheLimit = 30;
    private const int MinutesUntilOldestEntryLeaves = 50;
    private const int SecondsInsideTheWindow = 1;
    private const int OneTransaction = 1;
    private const int MillisecondsToEnterWithoutWaiting = 250;
    private const int MillisecondsToStartAnEntry = 10_000;

    private static readonly DateTime _now = new(2026, 11, 30, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _windowStart = _now - GuestPolicy.EntryWindow;
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "1.0.0");
    private static readonly ClientConnection _outdatedConnection = new("10.0.0.7", "device-1", "0.1.0");

    private static readonly ClientConnection _otherConnection = new(
        OtherIpAddress,
        "device-2",
        "1.0.0");

    private static readonly string[] _freeFriendCodes = ["ZT8M3A", "ZT8M3B", "ZT8M3C", "ZT8M3D", "ZT8M3E"];

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeFriendCodeGenerator _friendCodeGenerator = new();
    private readonly GuestEntryService _guestEntryService;

    public TestGuestEntryService()
    {
        var tokenGenerator = new FakeSessionTokenGenerator();
        _guestEntryService = new GuestEntryService(_unitOfWork, _friendCodeGenerator, tokenGenerator);
        _unitOfWork.AccountRepository.NextGuestNumber = GuestNumber;
    }

    [Fact]
    public void EnterAsGuest_NewGuest_MarksThePlayerAsGuest()
    {
        LoggedInPlayer player = _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.True(player.IsGuest);
    }

    [Fact]
    public void EnterAsGuest_OutdatedClient_ThrowsOutdatedClientException()
    {
        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_outdatedConnection, _now);

        Assert.Throws<OutdatedClientException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_OutdatedClientAtTheAddressLimit_ThrowsOutdatedClientException()
    {
        AddEntriesAtTheLimit(_outdatedConnection);

        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_outdatedConnection, _now);

        Assert.Throws<OutdatedClientException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_OutdatedClient_DoesNotCreateAnAccount()
    {
        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_outdatedConnection, _now);

        _ = Record.Exception(enterAsGuest);

        Assert.Null(_unitOfWork.AccountRepository.LastAddedAccount);
    }

    [Fact]
    public void EnterAsGuest_OutdatedClient_RecordsClientOutdated()
    {
        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_outdatedConnection, _now);

        _ = Record.Exception(enterAsGuest);

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Equal(AccessLogResult.ClientOutdated, accessLog.Result);
    }

    [Fact]
    public void EnterAsGuest_OutdatedClient_RecordsNoIdentifier()
    {
        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_outdatedConnection, _now);

        _ = Record.Exception(enterAsGuest);

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Equal(string.Empty, accessLog.EnteredIdentifier);
    }

    [Fact]
    public void EnterAsGuest_NextGuestNumber_NamesTheGuestWithIt()
    {
        LoggedInPlayer player = _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Equal(GuestNickname, player.Nickname);
    }

    [Fact]
    public void EnterAsGuest_NewGuest_ReturnsTheSessionToken()
    {
        LoggedInPlayer player = _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Equal(FakeSessionTokenGenerator.Token, player.SessionToken);
    }

    [Fact]
    public void EnterAsGuest_NewGuest_ReturnsTheDefaultLanguage()
    {
        LoggedInPlayer player = _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Equal(AccountPolicy.EnglishLanguageCode, player.PreferredLanguage);
    }

    [Fact]
    public void EnterAsGuest_SecondGuest_TakesTheNextNumber()
    {
        _guestEntryService.EnterAsGuest(_connection, _now);
        _friendCodeGenerator.NextCode = OtherFriendCode;

        LoggedInPlayer secondPlayer = _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Equal(NextGuestNickname, secondPlayer.Nickname);
    }

    [Fact]
    public void EnterAsGuest_NewGuest_AddsAGuestAccount()
    {
        _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Equal(AccountType.Guest, _unitOfWork.AccountRepository.LastAddedAccount?.AccountType);
    }

    [Fact]
    public void EnterAsGuest_NewGuest_GivesTheGuestTheDrawnFriendCode()
    {
        _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Equal(FakeFriendCodeGenerator.FriendCode, _unitOfWork.AccountRepository.LastAddedAccount?.FriendCode);
    }

    [Fact]
    public void EnterAsGuest_NewGuest_OpensASessionFromTheConnection()
    {
        _guestEntryService.EnterAsGuest(_connection, _now);

        Session session = Assert.Single(_unitOfWork.SessionRepository.Sessions);
        Assert.Equal(_connection.DeviceFingerprint, session.DeviceFingerprint);
    }

    [Fact]
    public void EnterAsGuest_NewGuest_RecordsGuestCreated()
    {
        _guestEntryService.EnterAsGuest(_connection, _now);

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Equal(AccessLogResult.GuestCreated, accessLog.Result);
    }

    [Fact]
    public void EnterAsGuest_NewGuest_RecordsTheGuestNicknameInTheAccessLog()
    {
        _guestEntryService.EnterAsGuest(_connection, _now);

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Equal(GuestNickname, accessLog.EnteredIdentifier);
    }

    [Fact]
    public void EnterAsGuest_NewGuest_RecordsTheGuestAccountInTheAccessLog()
    {
        _guestEntryService.EnterAsGuest(_connection, _now);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs.Single();
        Assert.Equal(_unitOfWork.AccountRepository.LastAddedAccount?.AccountId, accessLog.AccountId);
    }

    [Fact]
    public async Task EnterAsGuest_AnotherEntryInProgress_WaitsForIt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using var hasFirstEntryStarted = new ManualResetEventSlim();
        using var canFirstEntryFinish = new ManualResetEventSlim();
        GuestEntryService slowEntryService = CreateSlowEntryService(hasFirstEntryStarted, canFirstEntryFinish);
        Task firstEntry = Task.Run(() => slowEntryService.EnterAsGuest(_connection, _now), cancellationToken);
        hasFirstEntryStarted.Wait(MillisecondsToStartAnEntry, cancellationToken);
        Task secondEntry = Task.Run(() => _guestEntryService.EnterAsGuest(_connection, _now), cancellationToken);

        Task firstToFinish = await Task.WhenAny(
            secondEntry,
            Task.Delay(MillisecondsToEnterWithoutWaiting, cancellationToken));
        canFirstEntryFinish.Set();
        await Task.WhenAll(firstEntry, secondEntry);

        Assert.NotSame(secondEntry, firstToFinish);
    }

    [Fact]
    public void EnterAsGuest_NewGuest_SavesEverythingInOneTransaction()
    {
        _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Equal(OneTransaction, _unitOfWork.TransactionCount);
    }

    [Fact]
    public void EnterAsGuest_TransactionFails_AddsNoAccount()
    {
        _unitOfWork.TransactionFailure = new InvalidOperationException();
        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_connection, _now);

        _ = Record.Exception(enterAsGuest);

        Assert.Null(_unitOfWork.AccountRepository.LastAddedAccount);
    }

    [Fact]
    public void EnterAsGuest_TransactionFails_OpensNoSession()
    {
        _unitOfWork.TransactionFailure = new InvalidOperationException();
        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_connection, _now);

        _ = Record.Exception(enterAsGuest);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void EnterAsGuest_FriendCodeTakenWhileSaving_ThrowsFriendCodeUnavailableException()
    {
        _unitOfWork.TransactionFailure = new DuplicateAccountFieldException(AccountUniqueField.FriendCode);

        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Throws<FriendCodeUnavailableException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_NicknameTakenWhileSaving_KeepsTheDuplicateField()
    {
        _unitOfWork.TransactionFailure = new DuplicateAccountFieldException(AccountUniqueField.Nickname);

        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Throws<DuplicateAccountFieldException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_EveryFriendCodeTaken_ThrowsFriendCodeUnavailableException()
    {
        AddAccountWithDrawnFriendCode();

        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Throws<FriendCodeUnavailableException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_EveryFriendCodeTaken_TakesNoGuestNumber()
    {
        AddAccountWithDrawnFriendCode();
        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_connection, _now);

        _ = Record.Exception(enterAsGuest);

        Assert.Equal(GuestNumber, _unitOfWork.AccountRepository.NextGuestNumber);
    }

    [Fact]
    public void EnterAsGuest_AddressReachedTheLimit_ThrowsGuestEntryRejectedException()
    {
        AddEntriesAtTheLimit(_connection);

        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Throws<GuestEntryRejectedException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_AddressReachedTheLimit_ReportsMinutesUntilTheOldestEntryLeaves()
    {
        AddEntriesAtTheLimit(_connection);

        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_connection, _now);

        GuestEntryRejectedException rejection = Assert.Throws<GuestEntryRejectedException>(enterAsGuest);
        Assert.Equal(MinutesUntilOldestEntryLeaves, rejection.RemainingMinutes);
    }

    [Fact]
    public void EnterAsGuest_AddressWentPastTheLimit_ReportsMinutesUntilEnoughEntriesLeave()
    {
        DateTime entryPastTheLimitAt = _now.AddMinutes(-MinutesSinceEntryPastTheLimit);
        AddEarlierEntry(AccessLogResult.GuestCreated, _connection, entryPastTheLimitAt);
        AddEntriesAtTheLimit(_connection);

        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_connection, _now);

        GuestEntryRejectedException rejection = Assert.Throws<GuestEntryRejectedException>(enterAsGuest);
        Assert.Equal(MinutesUntilOldestEntryLeaves, rejection.RemainingMinutes);
    }

    [Fact]
    public void EnterAsGuest_AddressReachedTheLimit_TakesNoGuestNumber()
    {
        AddEntriesAtTheLimit(_connection);
        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_connection, _now);

        _ = Record.Exception(enterAsGuest);

        Assert.Equal(GuestNumber, _unitOfWork.AccountRepository.NextGuestNumber);
    }

    [Fact]
    public void EnterAsGuest_AddressUsedUpItsEntries_RejectsTheNextGuest()
    {
        foreach (string friendCode in _freeFriendCodes)
        {
            _friendCodeGenerator.NextCode = friendCode;
            _guestEntryService.EnterAsGuest(_connection, _now);
        }

        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Throws<GuestEntryRejectedException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_AddressBelowTheLimit_LetsTheGuestIn()
    {
        AddRecentGuestEntries(_connection, EntriesBelowLimit);

        LoggedInPlayer player = _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.True(player.IsGuest);
    }

    [Fact]
    public void EnterAsGuest_OtherAddressReachedTheLimit_LetsTheGuestIn()
    {
        AddEntriesAtTheLimit(_otherConnection);

        LoggedInPlayer player = _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.True(player.IsGuest);
    }

    [Fact]
    public void EnterAsGuest_OldestEntryJustInsideTheWindow_RejectsTheGuest()
    {
        AddRecentGuestEntries(_connection, EntriesBelowLimit);
        DateTime justInsideTheWindow = _windowStart.AddSeconds(SecondsInsideTheWindow);
        AddEarlierEntry(AccessLogResult.GuestCreated, _connection, justInsideTheWindow);

        Action enterAsGuest = () => _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.Throws<GuestEntryRejectedException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_OldestEntryExactlyOneWindowAgo_LetsTheGuestIn()
    {
        AddRecentGuestEntries(_connection, EntriesBelowLimit);
        AddEarlierEntry(AccessLogResult.GuestCreated, _connection, _windowStart);

        LoggedInPlayer player = _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.True(player.IsGuest);
    }

    [Fact]
    public void EnterAsGuest_RegisteredLoginsFromTheAddress_DoNotCountTowardTheLimit()
    {
        DateTime loggedInAt = _now.AddMinutes(-MinutesSinceRecentEntries);
        for (int login = 0; login < GuestPolicy.MaximumEntriesPerAddress; login++)
        {
            AddEarlierEntry(AccessLogResult.LoginSucceeded, _connection, loggedInAt);
        }

        LoggedInPlayer player = _guestEntryService.EnterAsGuest(_connection, _now);

        Assert.True(player.IsGuest);
    }

    private void AddAccountWithDrawnFriendCode()
    {
        Account owner = AccountSampleFactory.CreatePendingWithFriendCode(
            OwnerNickname,
            OwnerEmail,
            FakeFriendCodeGenerator.FriendCode);
        _unitOfWork.AccountRepository.AddAccount(owner);
    }

    private void AddEntriesAtTheLimit(ClientConnection connection)
    {
        DateTime oldestEntryAt = _now.AddMinutes(-MinutesSinceOldestEntry);
        AddEarlierEntry(AccessLogResult.GuestCreated, connection, oldestEntryAt);
        AddRecentGuestEntries(connection, EntriesBelowLimit);
    }

    private static GuestEntryService CreateSlowEntryService(
        ManualResetEventSlim hasStarted,
        ManualResetEventSlim canFinish)
    {
        IFriendCodeGenerator slowGenerator = Substitute.For<IFriendCodeGenerator>();
        slowGenerator.CreateCode().Returns(OtherFriendCode);
        slowGenerator.When(generator => generator.CreateCode()).Do(_ => hasStarted.Set());
        slowGenerator.When(generator => generator.CreateCode()).Do(_ => canFinish.Wait());
        return new GuestEntryService(new FakeUnitOfWork(), slowGenerator, new FakeSessionTokenGenerator());
    }

    private void AddRecentGuestEntries(ClientConnection connection, int entryCount)
    {
        DateTime recentEntryAt = _now.AddMinutes(-MinutesSinceRecentEntries);
        for (int entry = 0; entry < entryCount; entry++)
        {
            AddEarlierEntry(AccessLogResult.GuestCreated, connection, recentEntryAt);
        }
    }

    private void AddEarlierEntry(AccessLogResult result, ClientConnection connection, DateTime occurredAt)
    {
        var attempt = new AccessAttempt(GuestNickname, connection, occurredAt);
        var accessLog = new AccessLog(result, attempt, accountId: null);
        _unitOfWork.AccessLogRepository.Add(accessLog);
    }
}
