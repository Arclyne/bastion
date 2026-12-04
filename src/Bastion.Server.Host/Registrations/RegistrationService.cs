using System;
using System.Data.Common;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Registrations;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Registrations;
using Bastion.Server.Host.Accounts;
using Bastion.Server.Host.Common;
using CoreWCF;
using log4net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ContractRegistrationForm = Bastion.Contracts.Registrations.RegistrationForm;
using ContractVerificationCodeDelivery = Bastion.Contracts.Registrations.VerificationCodeDelivery;
using DomainRegistrationField = Bastion.Server.Application.Registrations.RegistrationField;
using DomainRegistrationForm = Bastion.Server.Application.Registrations.RegistrationForm;
using DomainVerificationCodeDelivery = Bastion.Server.Application.Registrations.VerificationCodeDelivery;

namespace Bastion.Server.Host.Registrations;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class RegistrationService : IRegistrationService
{
    private const string ServerFailureReason = "The server could not complete the registration.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(RegistrationService));

    private static readonly DomainRegistrationField[] _allFields =
    [
        DomainRegistrationField.PreferredLanguage,
        DomainRegistrationField.BirthDate,
        DomainRegistrationField.Nickname,
        DomainRegistrationField.Email,
        DomainRegistrationField.Password,
        DomainRegistrationField.TermsLanguage,
    ];

    private static readonly string[] _noSuggestions = [];

    private static readonly RegistrationRejection _missingAnswersRejection = new RegistrationRejection(
        RegistrationProblem.InvalidData,
        _allFields,
        _noSuggestions);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;

    public RegistrationService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public ContractVerificationCodeDelivery Register(ContractRegistrationForm? form, ClientDevice? device)
    {
        if (form is null || device is null)
        {
            var missingAnswers = new RegistrationRejectedException(_missingAnswersRejection);
            throw RegistrationTranslator.ToFault(missingAnswers);
        }

        ClientConnection connection = LoginTranslator.ToConnection(device, CallerAddress.GetCurrent());
        AccessAttempt attempt = RegistrationTranslator.ToAttempt(form.Email, connection, GetUtcNow());
        DomainRegistrationForm registrationForm = RegistrationTranslator.ToForm(form);
        Func<ContractVerificationCodeDelivery> register = () => RegisterInRequestScope(attempt, registrationForm);
        return TranslateRegistrationFailures(nameof(Register), connection.IpAddress, register);
    }

    /// <inheritdoc/>
    public void VerifyEmail(string? identifier, string? code, ClientDevice? device)
    {
        ClientConnection connection = RequireConnection(device);
        AccessAttempt attempt = RegistrationTranslator.ToAttempt(identifier, connection, GetUtcNow());
        string enteredCode = code ?? string.Empty;
        Action verifyEmail = () => VerifyEmailInRequestScope(attempt, enteredCode);
        TranslateRegistrationFailures(nameof(VerifyEmail), connection.IpAddress, verifyEmail);
    }

    /// <inheritdoc/>
    public ContractVerificationCodeDelivery ResendVerificationCode(string? identifier, ClientDevice? device)
    {
        ClientConnection connection = RequireConnection(device);
        AccessAttempt attempt = RegistrationTranslator.ToAttempt(identifier, connection, GetUtcNow());
        Func<ContractVerificationCodeDelivery> resendVerificationCode = () => ResendInRequestScope(attempt);
        return TranslateRegistrationFailures(
            nameof(ResendVerificationCode),
            connection.IpAddress,
            resendVerificationCode);
    }

    private ContractVerificationCodeDelivery RegisterInRequestScope(AccessAttempt attempt, DomainRegistrationForm form)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IAccountRegistrationService accountRegistrationService =
            scope.ServiceProvider.GetRequiredService<IAccountRegistrationService>();
        DomainVerificationCodeDelivery delivery = accountRegistrationService.Register(attempt, form);
        return RegistrationTranslator.ToContractDelivery(delivery);
    }

    private static ClientConnection RequireConnection(ClientDevice? device)
    {
        if (device is null)
        {
            var missingDevice = new VerificationRejectedException(VerificationRejection.Invalid);
            throw RegistrationTranslator.ToFault(missingDevice);
        }

        return LoginTranslator.ToConnection(device, CallerAddress.GetCurrent());
    }

    private void VerifyEmailInRequestScope(AccessAttempt attempt, string enteredCode)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IAccountRegistrationService accountRegistrationService =
            scope.ServiceProvider.GetRequiredService<IAccountRegistrationService>();
        accountRegistrationService.VerifyEmail(attempt, enteredCode);
    }

    private ContractVerificationCodeDelivery ResendInRequestScope(AccessAttempt attempt)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IAccountRegistrationService accountRegistrationService =
            scope.ServiceProvider.GetRequiredService<IAccountRegistrationService>();
        DomainVerificationCodeDelivery delivery = accountRegistrationService.ResendVerificationCode(attempt);
        return RegistrationTranslator.ToContractDelivery(delivery);
    }

    private static TResult TranslateRegistrationFailures<TResult>(
        string operationName,
        string ipAddress,
        Func<TResult> operation)
    {
        try
        {
            return operation();
        }
        catch (RegistrationRejectedException ex)
        {
            throw RegistrationTranslator.ToFault(ex);
        }
        catch (VerificationRejectedException ex)
        {
            throw RegistrationTranslator.ToFault(ex);
        }
        catch (VerificationResendThrottledException ex)
        {
            throw RegistrationTranslator.ToFault(ex);
        }
        catch (FriendCodeUnavailableException ex)
        {
            _logger.Error($"No free friend code was found. Operation={operationName}; IpAddress={ipAddress}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (ConcurrentChangeException ex)
        {
            _logger.Error(
                $"Another request changed the same rows. Operation={operationName}; IpAddress={ipAddress}",
                ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DbUpdateException ex)
        {
            _logger.Error($"The registration could not be saved. Operation={operationName}; IpAddress={ipAddress}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DbException ex)
        {
            _logger.Error($"A database command failed. Operation={operationName}; IpAddress={ipAddress}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private static void TranslateRegistrationFailures(string operationName, string ipAddress, Action operation)
    {
        Func<bool> completeOperation = () => CompleteOperation(operation);
        TranslateRegistrationFailures(operationName, ipAddress, completeOperation);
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
