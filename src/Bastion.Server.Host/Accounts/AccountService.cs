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
using Bastion.Server.Application.Common;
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
    private readonly IConcurrentChangeRetry _changeRetry;
    private readonly TimeProvider _timeProvider;

    public AccountService(
        ILoginService loginService,
        IGuestEntryService guestEntryService,
        IConcurrentChangeRetry changeRetry,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(loginService);
        ArgumentNullException.ThrowIfNull(guestEntryService);
        ArgumentNullException.ThrowIfNull(changeRetry);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _loginService = loginService;
        _guestEntryService = guestEntryService;
        _changeRetry = changeRetry;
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
        ClientConnection connection = RequireVerificationConnection(device);
        VerificationAnswer verificationAnswer = TwoFactorTranslator.RequireAnswer(answer);
        DateTime now = GetUtcNow();
        Func<LoggedInPlayer> completeLogIn = () => _loginService.CompleteLogIn(verificationAnswer, connection, now);
        LoggedInPlayer player = TranslateLoginFailures(nameof(CompleteLogIn), completeLogIn);
        return LoginTranslator.ToSession(player);
    }

    /// <inheritdoc/>
    public void SendLoginEmailCode(string? verificationToken, ClientDevice? device)
    {
        ClientConnection connection = RequireVerificationConnection(device);
        string token = TwoFactorTranslator.RequireVerificationToken(verificationToken);
        DateTime now = GetUtcNow();
        Action sendEmailCode = () => _loginService.SendEmailCode(token, connection, now);
        TranslateLoginFailures(nameof(SendLoginEmailCode), sendEmailCode);
    }

    /// <inheritdoc/>
    public PlayerSession CompleteLogInWithEmailCode(EmailCodeAnswer? answer, ClientDevice? device)
    {
        ClientConnection connection = RequireVerificationConnection(device);
        VerificationAnswer verificationAnswer = TwoFactorTranslator.RequireEmailAnswer(answer);
        DateTime now = GetUtcNow();
        Func<LoggedInPlayer> completeLogIn =
            () => _loginService.CompleteLogInWithEmailCode(verificationAnswer, connection, now);
        LoggedInPlayer player = TranslateLoginFailures(nameof(CompleteLogInWithEmailCode), completeLogIn);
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
        Action abandonLogIn = () => _loginService.AbandonLogIn(verificationToken, connection, now);
        AbandonQuietly(abandonLogIn);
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

    private static ClientConnection RequireVerificationConnection(ClientDevice? device)
    {
        if (device is null)
        {
            throw TwoFactorTranslator.CreateMissingVerificationFault();
        }

        string ipAddress = CallerAddress.GetCurrent();
        ClientConnection connection = LoginTranslator.ToConnection(device, ipAddress);
        return connection;
    }

    private void AbandonQuietly(Action abandonLogIn)
    {
        Func<bool> completeAbandonment = () => CompleteOperation(abandonLogIn);
        try
        {
            _changeRetry.Run(completeAbandonment);
        }
        catch (ConcurrentChangeException ex)
        {
            _logger.Warn("A login abandonment clashed twice with another request.", ex);
        }
    }

    private TResult TranslateLoginFailures<TResult>(string operationName, Func<TResult> operation)
    {
        try
        {
            return _changeRetry.Run(operation);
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
        catch (TwoFactorCodeRejectedException ex)
        {
            throw LoginTranslator.ToFault(ex);
        }
        catch (EmailCodeNotSentException ex)
        {
            throw TwoFactorTranslator.ToFault(ex);
        }
        catch (GuestEntryRejectedException ex)
        {
            throw LoginTranslator.ToFault(ex);
        }
        catch (OutdatedClientException ex)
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
        catch (ConcurrentChangeException ex)
        {
            _logger.Error($"Another request changed the same rows twice. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (CryptographicException ex)
        {
            _logger.Error($"The second-factor key could not be read. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private void TranslateLoginFailures(string operationName, Action operation)
    {
        Func<bool> completeOperation = () => CompleteOperation(operation);
        TranslateLoginFailures(operationName, completeOperation);
    }

    private static bool CompleteOperation(Action operation)
    {
        operation();
        return true;
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
