using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public interface ITwoFactorVerifier
{
    AuthenticatorSetup StartSetup(Account account, DateTime now);

    PendingVerification Start(Account account, DateTime now);

    Lookup<VerificationCode> FindPending(string verificationToken);

    Account Verify(EnteredAuthenticatorCode enteredCode, ClientConnection connection, DateTime now);

    void SendEmailCode(RequestedEmailCode requestedCode, ClientConnection connection, DateTime now);

    Account VerifyEmailCode(EnteredEmailCode enteredCode, ClientConnection connection, DateTime now);

    void Cancel(VerificationCode twoFactorStep);
}
