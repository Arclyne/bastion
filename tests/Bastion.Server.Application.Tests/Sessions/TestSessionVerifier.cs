using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Accounts;
using Bastion.Server.Application.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Application.Tests.Sessions;

public sealed class TestSessionVerifier
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string UnknownToken = "other-token";
    private const int MinutesAfterIssue = 1;
    private const int GuestNumber = 4821;
    private const string GuestFriendCode = "GST4K2";
    private const byte ChosenIconId = 9;
    private const int SessionId = 77;
    private const int MissingSessionId = 78;
    private const int MissingAccountId = 41;

    private static readonly DateTime _issuedAt = new(2026, 10, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _beforeExpiry = _issuedAt.AddMinutes(MinutesAfterIssue);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionTokenGenerator _tokenGenerator = new();
    private readonly SessionVerifier _verifier;

    public TestSessionVerifier()
    {
        _verifier = new SessionVerifier(_unitOfWork, _tokenGenerator);
    }

    [Fact]
    public void Verify_UnknownToken_ThrowsInvalidSessionException()
    {
        AddSession(Nickname);
        Action verify = () => _verifier.Verify(UnknownToken, _beforeExpiry);

        Assert.Throws<InvalidSessionException>(verify);
    }

    [Fact]
    public void Verify_ExpiredSession_ThrowsInvalidSessionException()
    {
        AddSession(Nickname);
        DateTime atExpiry = _issuedAt.AddHours(Session.MaximumLifetimeHours);

        Action verify = () => _verifier.Verify(FakeSessionTokenGenerator.Token, atExpiry);

        Assert.Throws<InvalidSessionException>(verify);
    }

    [Fact]
    public void Verify_ActiveSession_ReturnsNickname()
    {
        AddSession(Nickname);

        ConnectedPlayer player = _verifier.Verify(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Equal(Nickname, player.Nickname);
    }

    [Fact]
    public void Verify_AccountWithIcon_ReturnsSameIcon()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        account.ChangeIcon(ChosenIconId);
        AddSessionFor(account);

        ConnectedPlayer player = _verifier.Verify(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Equal(ChosenIconId, player.Avatar.IconId);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void Verify_EnglishOrSpanishNickname_ReturnsSameNickname(string nickname)
    {
        AddSession(nickname);

        ConnectedPlayer player = _verifier.Verify(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Equal(nickname, player.Nickname);
    }

    [Fact]
    public void VerifyIdentity_ActiveSession_ReturnsNickname()
    {
        AddSession(Nickname);

        PlayerIdentity identity = _verifier.VerifyIdentity(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Equal(Nickname, identity.Nickname);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void VerifyIdentity_EnglishOrSpanishNickname_ReturnsSameNickname(string nickname)
    {
        AddSession(nickname);

        PlayerIdentity identity = _verifier.VerifyIdentity(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Equal(nickname, identity.Nickname);
    }

    [Fact]
    public void VerifyRegistered_UnknownToken_ThrowsInvalidSessionException()
    {
        Action verifyRegistered = () => _verifier.VerifyRegistered(UnknownToken, _beforeExpiry);

        Assert.Throws<InvalidSessionException>(verifyRegistered);
    }

    [Fact]
    public void VerifyRegistered_GuestSession_ThrowsGuestAccountException()
    {
        AddGuestSession();
        Action verifyRegistered = () => _verifier.VerifyRegistered(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Throws<GuestAccountException>(verifyRegistered);
    }

    [Fact]
    public void VerifyRegistered_RegisteredSession_ReturnsNickname()
    {
        AddSession(Nickname);

        ConnectedPlayer player = _verifier.VerifyRegistered(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Equal(Nickname, player.Nickname);
    }

    [Fact]
    public void VerifyRegisteredIdentity_UnknownToken_ThrowsInvalidSessionException()
    {
        AddSession(Nickname);
        Action verifyRegisteredIdentity = () => _verifier.VerifyRegisteredIdentity(UnknownToken, _beforeExpiry);

        Assert.Throws<InvalidSessionException>(verifyRegisteredIdentity);
    }

    [Fact]
    public void VerifyRegisteredIdentity_GuestSession_ThrowsGuestAccountException()
    {
        AddGuestSession();
        Action verifyRegisteredIdentity = () => _verifier.VerifyRegisteredIdentity(
            FakeSessionTokenGenerator.Token,
            _beforeExpiry);

        Assert.Throws<GuestAccountException>(verifyRegisteredIdentity);
    }

    [Fact]
    public void VerifyRegisteredIdentity_RegisteredSession_ReturnsNickname()
    {
        AddSession(Nickname);

        PlayerIdentity identity = _verifier.VerifyRegisteredIdentity(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Equal(Nickname, identity.Nickname);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void VerifyRegisteredIdentity_EnglishOrSpanishNickname_ReturnsSameNickname(string nickname)
    {
        AddSession(nickname);

        PlayerIdentity identity = _verifier.VerifyRegisteredIdentity(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Equal(nickname, identity.Nickname);
    }

    [Fact]
    public void VerifySession_ActiveSession_ReturnsItsSessionId()
    {
        AddSession(Nickname);

        PlayerSession playerSession = _verifier.VerifySession(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Equal(SessionId, playerSession.SessionId);
    }

    [Fact]
    public void VerifySession_ActiveSession_ReturnsItsAccount()
    {
        Session session = AddSession(Nickname);

        PlayerSession playerSession = _verifier.VerifySession(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Equal(session.AccountId, playerSession.AccountId);
    }

    [Fact]
    public void VerifySession_GuestSession_MarksItAsGuest()
    {
        AddGuestSession();

        PlayerSession playerSession = _verifier.VerifySession(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.True(playerSession.IsGuest);
    }

    [Fact]
    public void VerifySession_RegisteredSession_DoesNotMarkItAsGuest()
    {
        AddSession(Nickname);

        PlayerSession playerSession = _verifier.VerifySession(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.False(playerSession.IsGuest);
    }

    [Fact]
    public void VerifySession_UnknownToken_ThrowsInvalidSessionException()
    {
        AddSession(Nickname);
        Action verifySession = () => _verifier.VerifySession(UnknownToken, _beforeExpiry);

        Assert.Throws<InvalidSessionException>(verifySession);
    }

    [Fact]
    public void VerifySession_AccountMissing_ThrowsInvalidSessionException()
    {
        AddSessionWithoutAccount();
        Action verifySession = () => _verifier.VerifySession(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Throws<InvalidSessionException>(verifySession);
    }

    [Fact]
    public void VerifySession_ClosedSession_ThrowsInvalidSessionException()
    {
        Session session = AddSession(Nickname);
        session.Close(SessionCloseReason.CredentialsChanged, _issuedAt);
        Action verifySession = () => _verifier.VerifySession(FakeSessionTokenGenerator.Token, _beforeExpiry);

        Assert.Throws<InvalidSessionException>(verifySession);
    }

    [Fact]
    public void VerifySession_NullToken_ThrowsArgumentNullException()
    {
        Action verifySession = () => _verifier.VerifySession(null!, _beforeExpiry);

        Assert.Throws<ArgumentNullException>("sessionToken", verifySession);
    }

    [Fact]
    public void IsSessionOpen_OpenSession_ReturnsTrue()
    {
        AddSession(Nickname);

        bool isOpen = _verifier.IsSessionOpen(SessionId);

        Assert.True(isOpen);
    }

    [Fact]
    public void IsSessionOpen_ClosedSession_ReturnsFalse()
    {
        Session session = AddSession(Nickname);
        session.Close(SessionCloseReason.CredentialsChanged, _issuedAt);

        bool isOpen = _verifier.IsSessionOpen(SessionId);

        Assert.False(isOpen);
    }

    [Fact]
    public void IsSessionOpen_UnknownSession_ReturnsFalse()
    {
        AddSession(Nickname);

        bool isOpen = _verifier.IsSessionOpen(MissingSessionId);

        Assert.False(isOpen);
    }

    private Session AddSession(string nickname)
    {
        Account account = AccountSampleFactory.CreatePending(nickname, Email);
        return AddSessionFor(account);
    }

    private Session AddSessionFor(Account account)
    {
        _unitOfWork.AccountRepository.AddAccount(account);
        return OpenSession(account.AccountId);
    }

    private void AddSessionWithoutAccount()
    {
        OpenSession(MissingAccountId);
    }

    private Session OpenSession(int accountId)
    {
        byte[] tokenHash = _tokenGenerator.Hash(FakeSessionTokenGenerator.Token);
        var session = new Session(accountId, tokenHash, _issuedAt, _connection);
        FakeSessions.AssignSessionId(session, SessionId);
        _unitOfWork.SessionRepository.Add(session);
        return session;
    }

    private void AddGuestSession()
    {
        var guest = Account.CreateGuest(GuestNumber, GuestFriendCode, _issuedAt);
        AddSessionFor(guest);
    }
}
