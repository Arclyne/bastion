using System;
using System.Collections.Generic;
using Bastion.Contracts.Registrations;
using ContractCodeDelivery = Bastion.Contracts.Registrations.VerificationCodeDelivery;
using ContractNicknameAvailability = Bastion.Contracts.Registrations.NicknameAvailability;

namespace Bastion.Client.Networking.Registrations;

public static class RegistrationContractTranslator
{
    private const RegistrationProblem NoProblem = (RegistrationProblem)(-1);
    private const AnswerField NoAnswerField = (AnswerField)(-1);
    private const EmailVerificationRejection NoVerificationRejection = (EmailVerificationRejection)(-1);
    private const VerificationCodeDelivery NoDelivery = (VerificationCodeDelivery)(-1);
    private const NicknameAvailability NoAvailability = (NicknameAvailability)(-1);

    private static readonly IReadOnlyDictionary<RegistrationRejectionReason, RegistrationProblem> _problemsByReason =
        new Dictionary<RegistrationRejectionReason, RegistrationProblem>
        {
            [RegistrationRejectionReason.InvalidData] = RegistrationProblem.InvalidData,
            [RegistrationRejectionReason.NicknameNotAllowed] = RegistrationProblem.NicknameNotAllowed,
            [RegistrationRejectionReason.NicknameInUse] = RegistrationProblem.NicknameInUse,
            [RegistrationRejectionReason.EmailInUse] = RegistrationProblem.EmailInUse,
            [RegistrationRejectionReason.OutdatedTerms] = RegistrationProblem.OutdatedTerms,
        };

    private static readonly IReadOnlyDictionary<RegistrationField, AnswerField> _answerFieldsByRegistrationField =
        new Dictionary<RegistrationField, AnswerField>
        {
            [RegistrationField.PreferredLanguage] = AnswerField.PreferredLanguage,
            [RegistrationField.BirthDate] = AnswerField.BirthDate,
            [RegistrationField.Nickname] = AnswerField.Nickname,
            [RegistrationField.Email] = AnswerField.Email,
            [RegistrationField.Password] = AnswerField.Password,
            [RegistrationField.TermsLanguage] = AnswerField.TermsLanguage,
        };

    private static readonly IReadOnlyDictionary<EmailVerificationRejectionReason, EmailVerificationRejection>
        _verificationRejectionsByReason = new Dictionary<EmailVerificationRejectionReason, EmailVerificationRejection>
        {
            [EmailVerificationRejectionReason.Invalid] = EmailVerificationRejection.Invalid,
            [EmailVerificationRejectionReason.Expired] = EmailVerificationRejection.Expired,
        };

    private static readonly IReadOnlyDictionary<ContractCodeDelivery, VerificationCodeDelivery>
        _deliveriesByContractDelivery = new Dictionary<ContractCodeDelivery, VerificationCodeDelivery>
        {
            [ContractCodeDelivery.Sent] = VerificationCodeDelivery.Sent,
            [ContractCodeDelivery.NotSent] = VerificationCodeDelivery.NotSent,
        };

    private static readonly IReadOnlyDictionary<ContractNicknameAvailability, NicknameAvailability>
        _availabilitiesByContractAvailability = new Dictionary<ContractNicknameAvailability, NicknameAvailability>
        {
            [ContractNicknameAvailability.Available] = NicknameAvailability.Available,
            [ContractNicknameAvailability.Invalid] = NicknameAvailability.Invalid,
            [ContractNicknameAvailability.NotAllowed] = NicknameAvailability.NotAllowed,
            [ContractNicknameAvailability.InUse] = NicknameAvailability.InUse,
        };

    public static RegistrationForm ToForm(AccountRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);

        var birthDate = registration.BirthDate.ToDateTime(TimeOnly.MinValue);
        return new RegistrationForm
        {
            Nickname = registration.Nickname,
            Email = registration.Email,
            Password = registration.Password,
            BirthDate = birthDate,
            PreferredLanguage = registration.PreferredLanguage,
            TermsVersion = registration.TermsVersion,
            TermsLanguage = registration.TermsLanguage,
        };
    }

    public static VerificationCodeDelivery ToDelivery(ContractCodeDelivery delivery)
    {
        VerificationCodeDelivery clientDelivery = _deliveriesByContractDelivery.GetValueOrDefault(delivery, NoDelivery);
        if (clientDelivery == NoDelivery)
        {
            throw new ArgumentOutOfRangeException(
                nameof(delivery),
                delivery,
                "Unsupported verification code delivery.");
        }

        return clientDelivery;
    }

    public static NicknameCheck ToCheck(NicknameCheckResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        NicknameAvailability availability = _availabilitiesByContractAvailability.GetValueOrDefault(
            result.Availability,
            NoAvailability);
        if (availability == NoAvailability)
        {
            throw new ArgumentOutOfRangeException(
                nameof(result),
                result.Availability,
                "Unsupported nickname availability.");
        }

        string[] suggestions = result.Suggestions ?? [];
        return new NicknameCheck
        {
            Availability = availability,
            Suggestions = suggestions,
        };
    }

    public static RegistrationRejection ToRejection(RegistrationRejectedFault fault)
    {
        ArgumentNullException.ThrowIfNull(fault);

        RegistrationProblem problem = ToProblem(fault.Reason);
        RegistrationField[] contractFields = fault.RejectedFields ?? [];
        AnswerField[] rejectedFields = Array.ConvertAll(contractFields, ToAnswerField);
        string[] nicknameSuggestions = fault.NicknameSuggestions ?? [];
        string currentTermsVersion = fault.CurrentTermsVersion ?? string.Empty;
        return new RegistrationRejection
        {
            Problem = problem,
            RejectedFields = rejectedFields,
            NicknameSuggestions = nicknameSuggestions,
            CurrentTermsVersion = currentTermsVersion,
        };
    }

    public static EmailVerificationRejection ToEmailVerificationRejection(EmailVerificationRejectionReason reason)
    {
        EmailVerificationRejection rejection = _verificationRejectionsByReason.GetValueOrDefault(
            reason,
            NoVerificationRejection);
        if (rejection == NoVerificationRejection)
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported email verification rejection.");
        }

        return rejection;
    }

    private static RegistrationProblem ToProblem(RegistrationRejectionReason reason)
    {
        RegistrationProblem problem = _problemsByReason.GetValueOrDefault(reason, NoProblem);
        if (problem == NoProblem)
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported registration rejection reason.");
        }

        return problem;
    }

    private static AnswerField ToAnswerField(RegistrationField field)
    {
        AnswerField answerField = _answerFieldsByRegistrationField.GetValueOrDefault(field, NoAnswerField);
        if (answerField == NoAnswerField)
        {
            throw new ArgumentOutOfRangeException(nameof(field), field, "Unsupported registration field.");
        }

        return answerField;
    }
}
