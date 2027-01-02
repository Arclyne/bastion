namespace Bastion.Server.Application.Mail;

public enum VerificationEmailKind
{
    Registration,
    LogIn,
    TwoFactorRemoval,
    TwoFactorRemovedNotice,
    PasswordChangedNotice,
    TwoFactorEnabledNotice,
}
