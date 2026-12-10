using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Languages;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Application.Tests.Accounts;

public sealed class TestPreferredLanguageService
{
    private const string Nickname = "pedro_peon";
    private const string Email = "pedro@example.com";
    private const string SessionToken = "session-of-pedro";
    private const string UnsupportedLanguageCode = "fr";
    private const int OneSave = 1;

    private static readonly DateTime _now = new(2026, 12, 10, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");
    private static readonly SessionAttempt _attempt = new(SessionToken, _connection, _now);

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly PreferredLanguageService _preferredLanguageService;

    public TestPreferredLanguageService()
    {
        _preferredLanguageService = new PreferredLanguageService(_unitOfWork, _sessionVerifier);
    }

    [Fact]
    public void ChangePreferredLanguage_SupportedLanguage_SavesItInTheAccount()
    {
        Account account = AddConnectedAccount();

        _preferredLanguageService.ChangePreferredLanguage(_attempt, AccountPolicy.EnglishLanguageCode);

        Assert.Equal(AccountPolicy.EnglishLanguageCode, account.PreferredLanguage);
    }

    [Fact]
    public void ChangePreferredLanguage_SupportedLanguage_SavesChangesOnce()
    {
        AddConnectedAccount();

        _preferredLanguageService.ChangePreferredLanguage(_attempt, AccountPolicy.EnglishLanguageCode);

        Assert.Equal(OneSave, _unitOfWork.SaveCount);
    }

    [Fact]
    public void ChangePreferredLanguage_UnsupportedLanguage_ThrowsUnsupportedLanguageException()
    {
        AddConnectedAccount();

        Action changeLanguage = () =>
            _preferredLanguageService.ChangePreferredLanguage(_attempt, UnsupportedLanguageCode);

        Assert.Throws<UnsupportedLanguageException>(changeLanguage);
    }

    [Fact]
    public void ChangePreferredLanguage_UnsupportedLanguage_KeepsTheLanguage()
    {
        Account account = AddConnectedAccount();
        Action changeLanguage = () =>
            _preferredLanguageService.ChangePreferredLanguage(_attempt, UnsupportedLanguageCode);

        _ = Record.Exception(changeLanguage);

        Assert.Equal(AccountPolicy.SpanishLanguageCode, account.PreferredLanguage);
    }

    [Fact]
    public void ChangePreferredLanguage_ClosedSession_ThrowsInvalidSessionException()
    {
        Action changeLanguage = () =>
            _preferredLanguageService.ChangePreferredLanguage(_attempt, AccountPolicy.EnglishLanguageCode);

        Assert.Throws<InvalidSessionException>(changeLanguage);
    }

    private Account AddConnectedAccount()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        account.Activate();
        _unitOfWork.AccountRepository.AddAccount(account);
        var player = new ConnectedPlayer(account.AccountId, Nickname);
        _sessionVerifier.Add(SessionToken, player);
        return account;
    }
}
