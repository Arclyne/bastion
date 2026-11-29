using System;
using Bastion.Server.Application.Security;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeTwoFactorProvider : ITwoFactorProvider
{
    public const string ValidCode = "123456";
    public const long ValidCodeTimeStep = 58_000_000;
    public const string SetupUri = "otpauth://totp/Bastion:marta_muros?secret=MZXW6YTBOI&issuer=Bastion";

    private const string ManualEntryKey = "MZXW6YTBOI";

    public static byte[] StoredSecret { get; } = [7, 7, 7];

    public AuthenticatorKey CreateKey(string accountName)
    {
        return new AuthenticatorKey(StoredSecret, ManualEntryKey, SetupUri);
    }

    public long FindMatchingTimeStep(byte[] storedSecret, string code, DateTime now)
    {
        if (code == ValidCode)
        {
            return ValidCodeTimeStep;
        }

        return ITwoFactorProvider.NoMatchingTimeStep;
    }
}
