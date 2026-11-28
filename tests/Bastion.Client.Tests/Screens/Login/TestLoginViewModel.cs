using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Screens.Login;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.Login;

public sealed class TestLoginViewModel
{
    private const string AnyPassword = "any-password";
    private const string MalformedIdentifier = "marta@";
    private const string WellFormedNickname = "marta_muros";
    private const string WellFormedEmail = "marta@example.com";
    private const string PaddedNickname = " marta_muros ";
    private const int NoLogIns = 0;
    private const int OneLogIn = 1;
    private const string VerificationToken = "verification-token";

    private static readonly DateTime _expiresAt = new DateTime(2026, 11, 27, 18, 5, 0, DateTimeKind.Utc);

    private readonly FakeAccountClient _accounts = new FakeAccountClient();
    private readonly FakeNavigator _navigator = new FakeNavigator();
    private readonly LoginViewModel _viewModel;

    public TestLoginViewModel()
    {
        var languages = new FakeLanguageService();
        _viewModel = new LoginViewModel(languages, _accounts, _navigator);
        _viewModel.Password = AnyPassword;
    }

    [Fact]
    public async Task LogIn_TwoFactorAccount_ShowsTheCodeScreen()
    {
        var pendingVerification = new PendingVerification(VerificationToken, _expiresAt);
        var cause = new InvalidOperationException();
        _accounts.LogInFailure = new TwoFactorRequiredException(pendingVerification, cause);
        _viewModel.Identifier = WellFormedNickname;

        await _viewModel.LogIn();

        Assert.Equal(VerificationToken, _navigator.LastPendingVerification?.VerificationToken);
    }

    [Fact]
    public async Task LogIn_MalformedIdentifier_MarksIdentifierMalformed()
    {
        _viewModel.Identifier = MalformedIdentifier;

        await _viewModel.LogIn();

        Assert.True(_viewModel.IsIdentifierMalformed);
    }

    [Fact]
    public async Task LogIn_MalformedIdentifier_DoesNotContactServer()
    {
        _viewModel.Identifier = MalformedIdentifier;

        await _viewModel.LogIn();

        Assert.Equal(NoLogIns, _accounts.LogInCount);
    }

    [Fact]
    public async Task LogIn_EmptyIdentifier_DoesNotMarkIdentifierMalformed()
    {
        _viewModel.Identifier = string.Empty;

        await _viewModel.LogIn();

        Assert.False(_viewModel.IsIdentifierMalformed);
    }

    [Theory]
    [InlineData(WellFormedNickname)]
    [InlineData(WellFormedEmail)]
    [InlineData(PaddedNickname)]
    [InlineData("peón_ñandú")]
    [InlineData("josé.peña@correo.mx")]
    public async Task LogIn_WellFormedIdentifier_ContactsServer(string identifier)
    {
        _viewModel.Identifier = identifier;

        await _viewModel.LogIn();

        Assert.Equal(OneLogIn, _accounts.LogInCount);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public async Task LogIn_EnglishOrSpanishIdentifier_SendsSameIdentifier(string identifier)
    {
        _viewModel.Identifier = identifier;

        await _viewModel.LogIn();

        Assert.Equal(identifier, _accounts.LastCredentials?.Identifier);
    }

    [Fact]
    public async Task Identifier_ChangedAfterMalformed_ClearsMalformedMark()
    {
        _viewModel.Identifier = MalformedIdentifier;
        await _viewModel.LogIn();

        _viewModel.Identifier = WellFormedNickname;

        Assert.False(_viewModel.IsIdentifierMalformed);
    }
}
