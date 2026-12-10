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

    Account Verify(VerificationAnswer answer, ClientConnection connection, DateTime now);
}
