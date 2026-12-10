using System;
using System.Collections.Generic;
using Bastion.Contracts.Registrations;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Registrations;
using Bastion.Server.Host.Common;
using CoreWCF;
using ContractNicknameAvailability = Bastion.Contracts.Registrations.NicknameAvailability;
using ContractRegistrationField = Bastion.Contracts.Registrations.RegistrationField;
using ContractRegistrationForm = Bastion.Contracts.Registrations.RegistrationForm;
using ContractVerificationCodeDelivery = Bastion.Contracts.Registrations.VerificationCodeDelivery;
using DomainNicknameAvailability = Bastion.Server.Application.Registrations.NicknameAvailability;
using DomainRegistrationField = Bastion.Server.Application.Registrations.RegistrationField;
using DomainRegistrationForm = Bastion.Server.Application.Registrations.RegistrationForm;
using DomainVerificationCodeDelivery = Bastion.Server.Application.Registrations.VerificationCodeDelivery;

namespace Bastion.Server.Host.Registrations;

public static class RegistrationTranslator
{
    private const RegistrationRejectionReason NoRegistrationReason = (RegistrationRejectionReason)(-1);
    private const ContractRegistrationField NoField = (ContractRegistrationField)(-1);
    private const EmailVerificationRejectionReason NoVerificationReason = (EmailVerificationRejectionReason)(-1);
    private const ContractVerificationCodeDelivery NoDelivery = (ContractVerificationCodeDelivery)(-1);
    private const ContractNicknameAvailability NoAvailability = (ContractNicknameAvailability)(-1);

    private static readonly DateOnly _unusableBirthDate = DateOnly.MinValue;

    private static readonly IReadOnlyDictionary<RegistrationProblem, RegistrationRejectionReason>
        _registrationReasonsByProblem = new Dictionary<RegistrationProblem, RegistrationRejectionReason>
        {
            [RegistrationProblem.InvalidData] = RegistrationRejectionReason.InvalidData,
            [RegistrationProblem.NicknameNotAllowed] = RegistrationRejectionReason.NicknameNotAllowed,
            [RegistrationProblem.NicknameInUse] = RegistrationRejectionReason.NicknameInUse,
            [RegistrationProblem.EmailInUse] = RegistrationRejectionReason.EmailInUse,
            [RegistrationProblem.OutdatedTerms] = RegistrationRejectionReason.OutdatedTerms,
        };

    private static readonly IReadOnlyDictionary<DomainRegistrationField, ContractRegistrationField>
        _contractFieldsByField = new Dictionary<DomainRegistrationField, ContractRegistrationField>
        {
            [DomainRegistrationField.PreferredLanguage] = ContractRegistrationField.PreferredLanguage,
            [DomainRegistrationField.BirthDate] = ContractRegistrationField.BirthDate,
            [DomainRegistrationField.Nickname] = ContractRegistrationField.Nickname,
            [DomainRegistrationField.Email] = ContractRegistrationField.Email,
            [DomainRegistrationField.Password] = ContractRegistrationField.Password,
            [DomainRegistrationField.TermsLanguage] = ContractRegistrationField.TermsLanguage,
        };

    private static readonly IReadOnlyDictionary<VerificationRejection, EmailVerificationRejectionReason>
        _verificationReasonsByRejection = new Dictionary<VerificationRejection, EmailVerificationRejectionReason>
        {
            [VerificationRejection.Invalid] = EmailVerificationRejectionReason.Invalid,
            [VerificationRejection.Expired] = EmailVerificationRejectionReason.Expired,
        };

    private static readonly IReadOnlyDictionary<DomainVerificationCodeDelivery, ContractVerificationCodeDelivery>
        _contractDeliveriesByDelivery = new Dictionary<DomainVerificationCodeDelivery, ContractVerificationCodeDelivery>
        {
            [DomainVerificationCodeDelivery.Sent] = ContractVerificationCodeDelivery.Sent,
            [DomainVerificationCodeDelivery.NotSent] = ContractVerificationCodeDelivery.NotSent,
        };

    public static DomainRegistrationForm ToForm(ContractRegistrationForm form)
    {
        ArgumentNullException.ThrowIfNull(form);

        string nickname = form.Nickname ?? string.Empty;
        string email = form.Email ?? string.Empty;
        string password = form.Password ?? string.Empty;
        DateOnly birthDate = ToBirthDate(form.BirthDate);
        string preferredLanguage = form.PreferredLanguage ?? string.Empty;
        string termsVersion = form.TermsVersion ?? string.Empty;
        string termsLanguage = form.TermsLanguage ?? string.Empty;
        return new DomainRegistrationForm
        {
            Nickname = nickname,
            Email = email,
            Password = password,
            BirthDate = birthDate,
            PreferredLanguage = preferredLanguage,
            TermsVersion = termsVersion,
            TermsLanguage = termsLanguage,
        };
    }

    public static AccessAttempt ToAttempt(string? identifier, ClientConnection connection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(connection);

        string enteredIdentifier = (identifier ?? string.Empty).Trim();
        return new AccessAttempt(enteredIdentifier, connection, now);
    }

    private static readonly IReadOnlyDictionary<DomainNicknameAvailability, ContractNicknameAvailability>
        _contractAvailabilitiesByAvailability = new Dictionary<DomainNicknameAvailability, ContractNicknameAvailability>
        {
            [DomainNicknameAvailability.Available] = ContractNicknameAvailability.Available,
            [DomainNicknameAvailability.Invalid] = ContractNicknameAvailability.Invalid,
            [DomainNicknameAvailability.NotAllowed] = ContractNicknameAvailability.NotAllowed,
            [DomainNicknameAvailability.InUse] = ContractNicknameAvailability.InUse,
        };

    public static NicknameCheckResult ToCheckResult(NicknameCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);

        ContractNicknameAvailability availability = _contractAvailabilitiesByAvailability.GetValueOrDefault(
            check.Availability,
            NoAvailability);
        if (availability == NoAvailability)
        {
            throw new ArgumentOutOfRangeException(
                nameof(check),
                check.Availability,
                "Unsupported nickname availability.");
        }

        return new NicknameCheckResult
        {
            Availability = availability,
            Suggestions = [.. check.Suggestions],
        };
    }

    public static ContractVerificationCodeDelivery ToContractDelivery(DomainVerificationCodeDelivery delivery)
    {
        ContractVerificationCodeDelivery contractDelivery = _contractDeliveriesByDelivery.GetValueOrDefault(
            delivery,
            NoDelivery);
        if (contractDelivery == NoDelivery)
        {
            throw new ArgumentOutOfRangeException(
                nameof(delivery),
                delivery,
                "Unsupported verification code delivery.");
        }

        return contractDelivery;
    }

    public static FaultException<RegistrationRejectedFault> ToFault(RegistrationRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        RegistrationRejection details = rejection.Rejection;
        RegistrationRejectionReason reason = ToRejectionReason(details.Problem);
        ContractRegistrationField[] rejectedFields = ContractArray.ConvertAll(details.RejectedFields, ToContractField);
        string[] nicknameSuggestions = [.. details.NicknameSuggestions];
        var fault = new RegistrationRejectedFault
        {
            Reason = reason,
            RejectedFields = rejectedFields,
            NicknameSuggestions = nicknameSuggestions,
            CurrentTermsVersion = TermsOfUse.CurrentVersion,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<EmailVerificationRejectedFault> ToFault(VerificationRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        EmailVerificationRejectionReason reason = ToVerificationReason(rejection.Rejection);
        var fault = new EmailVerificationRejectedFault
        {
            Reason = reason,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<EmailVerificationResendThrottledFault> ToFault(
        VerificationResendThrottledException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new EmailVerificationResendThrottledFault
        {
            RetryAfterSeconds = rejection.RemainingSeconds,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    private static DateOnly ToBirthDate(DateTime? birthDate)
    {
        DateOnly convertedBirthDate = _unusableBirthDate;
        if (birthDate is not null && IsCalendarDate(birthDate.Value))
        {
            convertedBirthDate = DateOnly.FromDateTime(birthDate.Value);
        }

        return convertedBirthDate;
    }

    private static bool IsCalendarDate(DateTime birthDate)
    {
        return birthDate.Kind != DateTimeKind.Local && birthDate.TimeOfDay == TimeSpan.Zero;
    }

    private static RegistrationRejectionReason ToRejectionReason(RegistrationProblem problem)
    {
        RegistrationRejectionReason reason = _registrationReasonsByProblem.GetValueOrDefault(
            problem,
            NoRegistrationReason);
        if (reason == NoRegistrationReason)
        {
            throw new ArgumentOutOfRangeException(nameof(problem), problem, "Unsupported registration problem.");
        }

        return reason;
    }

    private static ContractRegistrationField ToContractField(DomainRegistrationField field)
    {
        ContractRegistrationField contractField = _contractFieldsByField.GetValueOrDefault(field, NoField);
        if (contractField == NoField)
        {
            throw new ArgumentOutOfRangeException(nameof(field), field, "Unsupported registration field.");
        }

        return contractField;
    }

    private static EmailVerificationRejectionReason ToVerificationReason(VerificationRejection rejection)
    {
        EmailVerificationRejectionReason reason = _verificationReasonsByRejection.GetValueOrDefault(
            rejection,
            NoVerificationReason);
        if (reason == NoVerificationReason)
        {
            throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported verification rejection.");
        }

        return reason;
    }
}
