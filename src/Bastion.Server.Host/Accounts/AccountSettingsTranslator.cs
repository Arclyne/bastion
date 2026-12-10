using System;
using System.Collections.Generic;
using Bastion.Contracts.Accounts.Settings;
using Bastion.Server.Application.Accounts.Languages;
using Bastion.Server.Application.Accounts.Passwords;
using Bastion.Server.Host.Common;
using CoreWCF;

namespace Bastion.Server.Host.Accounts;

public static class AccountSettingsTranslator
{
    private const PasswordChangeRejectionReason NoReason = (PasswordChangeRejectionReason)(-1);

    private static readonly IReadOnlyDictionary<PasswordChangeRejection, PasswordChangeRejectionReason>
        _reasonsByRejection = new Dictionary<PasswordChangeRejection, PasswordChangeRejectionReason>
        {
            [PasswordChangeRejection.WrongPassword] = PasswordChangeRejectionReason.WrongPassword,
            [PasswordChangeRejection.SamePassword] = PasswordChangeRejectionReason.SamePassword,
            [PasswordChangeRejection.PolicyNotMet] = PasswordChangeRejectionReason.PolicyNotMet,
            [PasswordChangeRejection.GuestAccount] = PasswordChangeRejectionReason.GuestAccount,
        };

    public static PasswordChange RequireChange(PasswordChangeForm? form)
    {
        if (form is null)
        {
            var missingForm = new PasswordChangeRejectedException(PasswordChangeRejection.PolicyNotMet);
            throw ToFault(missingForm);
        }

        string currentPassword = form.CurrentPassword ?? string.Empty;
        string newPassword = form.NewPassword ?? string.Empty;
        return new PasswordChange(currentPassword, newPassword);
    }

    public static FaultException<PasswordChangeRejectedFault> ToFault(PasswordChangeRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        PasswordChangeRejectionReason reason = ToReason(rejection.Rejection);
        var fault = new PasswordChangeRejectedFault
        {
            Reason = reason,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static string RequireLanguageCode(string? languageCode)
    {
        if (languageCode is null)
        {
            var missingLanguage = new UnsupportedLanguageException(string.Empty);
            throw ToFault(missingLanguage);
        }

        return languageCode;
    }

    public static FaultException<UnsupportedLanguageFault> ToFault(UnsupportedLanguageException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new UnsupportedLanguageFault();
        return FaultExceptionFactory.Create(fault, rejection);
    }

    private static PasswordChangeRejectionReason ToReason(PasswordChangeRejection rejection)
    {
        PasswordChangeRejectionReason reason = _reasonsByRejection.GetValueOrDefault(rejection, NoReason);
        if (reason == NoReason)
        {
            throw new ArgumentOutOfRangeException(
                nameof(rejection),
                rejection,
                "Unsupported password-change rejection.");
        }

        return reason;
    }
}
