using System;
using System.Data.Common;
using System.Security.Cryptography;
using Bastion.Contracts.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Friends;
using Bastion.Server.Host.Common;
using CoreWCF;
using log4net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host.Accounts;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class AccountService : IAccountService
{
    private const string ServerFailureReason = "The server could not complete the login.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(AccountService));

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;

    public AccountService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _scopeFactory = scopeFactory;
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
        Func<PlayerSession> logIn = () => LogInInRequestScope(attempt, password);
        return TranslateLoginFailures(nameof(LogIn), connection.IpAddress, logIn);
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
        Func<PlayerSession> completeLogIn = () => CompleteLogInInRequestScope(verificationAnswer, connection, now);
        return TranslateLoginFailures(nameof(CompleteLogIn), connection.IpAddress, completeLogIn);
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
        Action abandonLogIn = () => AbandonLogInInRequestScope(verificationToken, connection, now);
        LogOneWayFailures(nameof(AbandonLogIn), connection.IpAddress, abandonLogIn);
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
        Func<PlayerSession> enterAsGuest = () => EnterAsGuestInRequestScope(connection, now);
        return TranslateLoginFailures(nameof(EnterAsGuest), connection.IpAddress, enterAsGuest);
    }

    private PlayerSession LogInInRequestScope(AccessAttempt attempt, string password)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ILoginService loginService = scope.ServiceProvider.GetRequiredService<ILoginService>();
        LoggedInPlayer player = loginService.LogIn(attempt, password);
        return LoginTranslator.ToSession(player);
    }

    private static PlayerSession TranslateLoginFailures(string operationName, string ipAddress, Func<PlayerSession> operation)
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
            _logger.Error($"No free friend code was found. Operation={operationName}; IpAddress={ipAddress}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DuplicateAccountFieldException ex)
        {
            _logger.Error($"An account value is already taken. Operation={operationName}; IpAddress={ipAddress}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (CryptographicException ex)
        {
            _logger.Error($"The second-factor key could not be read. Operation={operationName}; IpAddress={ipAddress}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DbUpdateException ex)
        {
            _logger.Error($"The login could not be saved. Operation={operationName}; IpAddress={ipAddress}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DbException ex)
        {
            _logger.Error($"A database command failed. Operation={operationName}; IpAddress={ipAddress}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private PlayerSession CompleteLogInInRequestScope(VerificationAnswer answer, ClientConnection connection, DateTime now)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ILoginService loginService = scope.ServiceProvider.GetRequiredService<ILoginService>();
        LoggedInPlayer player = loginService.CompleteLogIn(answer, connection, now);
        return LoginTranslator.ToSession(player);
    }

    private void AbandonLogInInRequestScope(string verificationToken, ClientConnection connection, DateTime now)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ILoginService loginService = scope.ServiceProvider.GetRequiredService<ILoginService>();
        loginService.AbandonLogIn(verificationToken, connection, now);
    }

    private static void LogOneWayFailures(string operationName, string ipAddress, Action operation)
    {
        try
        {
            operation();
        }
        catch (DbUpdateException ex)
        {
            _logger.Error($"The login abandonment could not be saved. Operation={operationName}; IpAddress={ipAddress}", ex);
        }
        catch (DbException ex)
        {
            _logger.Error($"A database command failed. Operation={operationName}; IpAddress={ipAddress}", ex);
        }
    }

    private PlayerSession EnterAsGuestInRequestScope(ClientConnection connection, DateTime now)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IGuestEntryService guestEntryService = scope.ServiceProvider.GetRequiredService<IGuestEntryService>();
        LoggedInPlayer guest = guestEntryService.EnterAsGuest(connection, now);
        return LoginTranslator.ToSession(guest);
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
