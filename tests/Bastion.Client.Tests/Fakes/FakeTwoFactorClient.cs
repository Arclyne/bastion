using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.TwoFactor;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeTwoFactorClient : ITwoFactorClient
{
    public const string SetupUri = "otpauth://totp/Bastion:marta_muros?secret=MZXW6YTBOI&issuer=Bastion";

    private const string ManualEntryKey = "MZXW6YTBOI";
    private const string VerificationToken = "verification-token";

    private static readonly DateTime _expiresAt = new(2026, 11, 27, 18, 5, 0, DateTimeKind.Utc);
    private static readonly PendingVerification _pendingVerification = new(VerificationToken, _expiresAt);

    private readonly TaskCompletionSource _enablingAbandonment = new();
    private readonly TaskCompletionSource _disablingAbandonment = new();

    public Task EnablingAbandoned => _enablingAbandonment.Task;

    public Task DisablingAbandoned => _disablingAbandonment.Task;

    public bool IsEnabled { get; set; }

    public Exception? StatusFailure { get; set; }

    public Action? WhileReadingStatus { get; set; }

    public int StatusReadCount { get; private set; }

    public Action? WhileCheckingPassword { get; set; }

    public Exception? PasswordFailure { get; set; }

    public int PasswordCheckCount { get; private set; }

    public Exception? CodeFailure { get; set; }

    public Action? WhileCheckingCode { get; set; }

    public int CodeCheckCount { get; private set; }

    public Exception? EmailCodeFailure { get; set; }

    public int EmailCodesSent { get; private set; }

    public Action? WhileSendingEmailCode { get; set; }

    public bool WasDisabledByEmail { get; private set; }

    public bool IsTwoFactorEnabled(string sessionToken)
    {
        StatusReadCount++;
        WhileReadingStatus?.Invoke();
        if (StatusFailure is not null)
        {
            throw StatusFailure;
        }

        return IsEnabled;
    }

    public AuthenticatorSetup StartEnablingTwoFactor(string sessionToken, string password)
    {
        PasswordCheckCount++;
        WhileCheckingPassword?.Invoke();
        if (PasswordFailure is not null)
        {
            throw PasswordFailure;
        }

        return new AuthenticatorSetup(SetupUri, ManualEntryKey, _pendingVerification);
    }

    public void CompleteEnablingTwoFactor(string sessionToken, PendingVerification pendingVerification, string authenticatorCode)
    {
        CodeCheckCount++;
        WhileCheckingCode?.Invoke();
        if (CodeFailure is not null)
        {
            throw CodeFailure;
        }

        IsEnabled = true;
    }

    public void AbandonEnablingTwoFactor(string sessionToken, PendingVerification pendingVerification)
    {
        _enablingAbandonment.TrySetResult();
    }

    public PendingVerification StartDisablingTwoFactor(string sessionToken, string password)
    {
        WhileCheckingPassword?.Invoke();
        if (PasswordFailure is not null)
        {
            throw PasswordFailure;
        }

        return _pendingVerification;
    }

    public void CompleteDisablingTwoFactor(string sessionToken, PendingVerification pendingVerification, string authenticatorCode)
    {
        if (CodeFailure is not null)
        {
            throw CodeFailure;
        }

        IsEnabled = false;
    }

    public void SendRemovalEmailCode(string sessionToken, PendingVerification pendingVerification)
    {
        WhileSendingEmailCode?.Invoke();
        if (EmailCodeFailure is not null)
        {
            throw EmailCodeFailure;
        }

        EmailCodesSent++;
    }

    public void CompleteDisablingWithEmailCode(string sessionToken, PendingVerification pendingVerification, string emailCode)
    {
        WhileCheckingCode?.Invoke();
        if (CodeFailure is not null)
        {
            throw CodeFailure;
        }

        IsEnabled = false;
        WasDisabledByEmail = true;
    }

    public void AbandonDisablingTwoFactor(string sessionToken, PendingVerification pendingVerification)
    {
        _disablingAbandonment.TrySetResult();
    }
}
