using System;
using System.Security.Cryptography;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.Login;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Guests;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Application.Friends.Search;
using Bastion.Server.Host.Common;
using CoreWCF;
using log4net;

namespace Bastion.Server.Host.Accounts;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class AccountService : IAccountService
{
    private const string ServerFailureReason = "The server could not complete the login.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(AccountService));

    private readonly ILoginService _loginService;
    private readonly IGuestEntryService _guestEntryService;
    private readonly TimeProvider _timeProvider;

    public AccountService(ILoginService loginService, IGuestEntryService guestEntryService, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(loginService);
        ArgumentNullException.ThrowIfNull(guestEntryService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _loginService = loginService;
        _guestEntryService = guestEntryService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public PlayerSession LogIn(PlayerCredentials? credentials, ClientDevice? device)
    {
        if (credentials is null || device is null)
        {
            var missingCredentials = new InvalidCredentialsException();
            throw LoginTranslator.ToFault(missingCredentials);
        }

        ClientConnection connection = LoginTranslator.ToConnection(device, CallerAddress.GetCurrent());
        DateTime now = GetUtcNow();
        AccessAttempt attempt = LoginTranslator.ToAttempt(credentials, connection, now);
        string password = credentials.Password ?? string.Empty;
        Func<LoggedInPlayer> logIn = () => _loginService.LogIn(attempt, password);
        LoggedInPlayer player = TranslateLoginFailures(nameof(LogIn), logIn);
        return LoginTranslator.ToSession(player);
    }

    /// <inheritdoc/>
    public PlayerSession CompleteLogIn(AuthenticatorAnswer? answer, ClientDevice? device)
    {
        if (device is null)
        {
            var missingDevice = new InvalidVerificationException();
            throw TwoFactorTranslator.ToFault(missingDevice);
        }

        VerificationAnswer verificationAnswer = TwoFactorTranslator.RequireAnswer(answer);
        ClientConnection connection = LoginTranslator.ToConnection(device, CallerAddress.GetCurrent());
        DateTime now = GetUtcNow();
        Func<LoggedInPlayer> completeLogIn = () => _loginService.CompleteLogIn(verificationAnswer, connection, now);
        LoggedInPlayer player = TranslateLoginFailures(nameof(CompleteLogIn), completeLogIn);
        return LoginTranslator.ToSession(player);
    }

    /// <inheritdoc/>
    public void AbandonLogIn(string? verificationToken, ClientDevice? device)
    {
        if (verificationToken is null || device is null)
        {
            _logger.Warn("A login abandonment arrived without its verification token or device.");
            return;
        }

        ClientConnection connection = LoginTranslator.ToConnection(device, CallerAddress.GetCurrent());
        DateTime now = GetUtcNow();
        _loginService.AbandonLogIn(verificationToken, connection, now);
    }

    /// <inheritdoc/>
    public PlayerSession EnterAsGuest(ClientDevice? device)
    {
        if (device is null)
        {
            var missingDevice = new InvalidCredentialsException();
            throw LoginTranslator.ToFault(missingDevice);
        }

        ClientConnection connection = LoginTranslator.ToConnection(device, CallerAddress.GetCurrent());
        DateTime now = GetUtcNow();
        Func<LoggedInPlayer> enterAsGuest = () => _guestEntryService.EnterAsGuest(connection, now);
        LoggedInPlayer guest = TranslateLoginFailures(nameof(EnterAsGuest), enterAsGuest);
        return LoginTranslator.ToSession(guest);
    }

    private static LoggedInPlayer TranslateLoginFailures(string operationName, Func<LoggedInPlayer> operation)
    {
        try
        {
            return operation();
        }
        catch (InvalidCredentialsException ex)
        {
            throw LoginTranslator.ToFault(ex);
        }
        catch (AccountRestrictedException ex)
        {
            throw LoginTranslator.ToFault(ex);
        }
        catch (TwoFactorRequiredException ex)
        {
            throw TwoFactorTranslator.ToFault(ex);
        }
        catch (InvalidVerificationException ex)
        {
            throw TwoFactorTranslator.ToFault(ex);
        }
        catch (AuthenticatorCodeRejectedException ex)
        {
            throw LoginTranslator.ToFault(ex);
        }
        catch (GuestEntryRejectedException ex)
        {
            throw LoginTranslator.ToFault(ex);
        }
        catch (FriendCodeUnavailableException ex)
        {
            _logger.Error($"No free friend code was found. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DuplicateAccountFieldException ex)
        {
            _logger.Error($"An account value is already taken. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (CryptographicException ex)
        {
            _logger.Error($"The second-factor key could not be read. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
