namespace Bastion.Domain.Auditing;

public enum AccessLogResult
{
    LoginSucceeded,
    AccountNotFound,
    AccountLocked,
    WrongPassword,
    AccountPending,
    AccountSanctioned,
    TwoFactorFailed,
    LoginAbandoned,
    TwoFactorEnabled,
    TwoFactorDisabled,
    RegistrationSucceeded,
    RegistrationRejected,
    RegistrationMailFailed,
    AccountVerified,
    PasswordChanged,
    VoluntaryLogout,
    GuestCreated,
}
