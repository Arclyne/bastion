using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Xunit;

namespace Bastion.Domain.Tests.Auditing;

public sealed class TestAccessLog
{
    private const string Identifier = "marta@example.com";
    private const char FillerLetter = 'a';
    private const int ExtraCharacters = 46;

    private static readonly DateTime _now = new DateTime(2026, 11, 27, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new ClientConnection("10.0.0.7", "device-1", "0.1.0");

    [Fact]
    public void Constructor_IdentifierWithinLimit_KeepsIdentifier()
    {
        var attempt = new AccessAttempt(Identifier, _connection, _now);

        var accessLog = new AccessLog(AccessLogResult.RegistrationRejected, attempt, accountId: null);

        Assert.Equal(Identifier, accessLog.EnteredIdentifier);
    }

    [Fact]
    public void Constructor_IdentifierOverLimit_KeepsMaximumLength()
    {
        int overLimitLength = AccountPolicy.MaximumLoginIdentifierLength + ExtraCharacters;
        string longIdentifier = new string(FillerLetter, overLimitLength);
        var attempt = new AccessAttempt(longIdentifier, _connection, _now);

        var accessLog = new AccessLog(AccessLogResult.RegistrationRejected, attempt, accountId: null);

        Assert.Equal(AccountPolicy.MaximumLoginIdentifierLength, accessLog.EnteredIdentifier?.Length);
    }
}
