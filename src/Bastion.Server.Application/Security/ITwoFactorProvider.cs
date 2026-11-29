using System;

namespace Bastion.Server.Application.Security;

public interface ITwoFactorProvider
{
    public const long NoMatchingTimeStep = -1;

    AuthenticatorKey CreateKey(string accountName);

    long FindMatchingTimeStep(byte[] storedSecret, string code, DateTime now);
}
