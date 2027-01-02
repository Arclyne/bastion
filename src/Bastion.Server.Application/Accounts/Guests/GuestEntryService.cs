using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends.Search;
using Bastion.Server.Application.Security;
using log4net;

namespace Bastion.Server.Application.Accounts.Guests;

/// <inheritdoc/>
public sealed class GuestEntryService : IGuestEntryService
{
    private const string NoIdentifier = "";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(GuestEntryService));
    private static readonly Lock _entryLock = new();

    private readonly IUnitOfWork _unitOfWork;
    private readonly IFriendCodeGenerator _friendCodeGenerator;
    private readonly ISessionTokenGenerator _tokenGenerator;

    public GuestEntryService(
        IUnitOfWork unitOfWork,
        IFriendCodeGenerator friendCodeGenerator,
        ISessionTokenGenerator tokenGenerator)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(friendCodeGenerator);
        ArgumentNullException.ThrowIfNull(tokenGenerator);

        _unitOfWork = unitOfWork;
        _friendCodeGenerator = friendCodeGenerator;
        _tokenGenerator = tokenGenerator;
    }

    /// <inheritdoc/>
    public LoggedInPlayer EnterAsGuest(ClientConnection connection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(connection);

        var attempt = new AccessAttempt(NoIdentifier, connection, now);
        ClientVersionCheck.RequireSupported(attempt, _unitOfWork);
        lock (_entryLock)
        {
            return AdmitGuest(connection, now);
        }
    }

    private LoggedInPlayer AdmitGuest(ClientConnection connection, DateTime now)
    {
        RejectWhenAddressLimitReached(connection.IpAddress, now);
        Account guest = CreateGuest(now);
        var attempt = new AccessAttempt(guest.Nickname, connection, now);
        GeneratedToken token = _tokenGenerator.Generate();
        SaveInTransaction(guest, token, attempt);
        _logger.Info($"Guest entry processed. Result={AccessLogResult.GuestCreated}; AccountId={guest.AccountId}");
        var guestPlayer = new LoggedInPlayer(token.Token, guest.Nickname, guest.PreferredLanguage)
        {
            IsGuest = true,
        };
        return guestPlayer;
    }

    private void RejectWhenAddressLimitReached(string ipAddress, DateTime now)
    {
        DateTime windowStart = now - GuestPolicy.EntryWindow;
        IReadOnlyList<DateTime> entryTimes = _unitOfWork.AccessLogs.ListGuestEntryTimesAfter(ipAddress, windowStart);
        if (entryTimes.Count < GuestPolicy.MaximumEntriesPerAddress)
        {
            return;
        }

        DateTime freeingEntryAt = FindEntryThatFreesASlot(entryTimes);
        int remainingMinutes = GuestPolicy.GetRemainingWaitMinutes(freeingEntryAt, now);
        _logger.Warn(
            $"Guest entry rejected by the address limit. RemainingMinutes={remainingMinutes}; IpAddress={ipAddress}");
        throw new GuestEntryRejectedException(remainingMinutes);
    }

    private static DateTime FindEntryThatFreesASlot(IReadOnlyList<DateTime> entryTimes)
    {
        IEnumerable<DateTime> orderedEntryTimes = entryTimes.Order();
        int entriesOverLimit = entryTimes.Count - GuestPolicy.MaximumEntriesPerAddress;
        DateTime freeingEntryAt = orderedEntryTimes.ElementAt(entriesOverLimit);
        return freeingEntryAt;
    }

    private Account CreateGuest(DateTime now)
    {
        string friendCode = PlayerDirectory.DrawFreeFriendCode(_unitOfWork.Accounts, _friendCodeGenerator);
        int guestNumber = _unitOfWork.Accounts.TakeNextGuestNumber();
        var guest = Account.CreateGuest(guestNumber, friendCode, now);
        return guest;
    }

    private void SaveInTransaction(Account guest, GeneratedToken token, AccessAttempt attempt)
    {
        Action saveGuest = () => SaveGuestWithSession(guest, token, attempt);
        try
        {
            _unitOfWork.RunInTransaction(saveGuest);
        }
        catch (DuplicateAccountFieldException ex) when (ex.Field == AccountUniqueField.FriendCode)
        {
            throw new FriendCodeUnavailableException(PlayerDirectory.FriendCodeTakenWhileSavingMessage, ex);
        }
    }

    private void SaveGuestWithSession(Account guest, GeneratedToken token, AccessAttempt attempt)
    {
        _unitOfWork.Accounts.Add(guest);
        _unitOfWork.SaveChanges();
        var session = new Session(guest.AccountId, token.TokenHash, attempt.OccurredAt, attempt.Connection);
        _unitOfWork.Sessions.Add(session);
        var accessLog = new AccessLog(AccessLogResult.GuestCreated, attempt, guest.AccountId);
        _unitOfWork.AccessLogs.Add(accessLog);
        _unitOfWork.SaveChanges();
    }
}
