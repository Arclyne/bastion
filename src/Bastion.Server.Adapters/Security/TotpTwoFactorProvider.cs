using System;
using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Bastion.Domain.Accounts;
using Bastion.Server.Application.Security;

namespace Bastion.Server.Adapters.Security;

public sealed class TotpTwoFactorProvider : ITwoFactorProvider
{
    public const int SecretByteCount = 20;

    private const string Issuer = "Bastion";
    private const int TimeStepSeconds = 30;
    private const int AcceptedStepDrift = 1;
    private const int DecimalBase = 10;
    private const int OffsetMask = 0x0F;
    private const int PositiveMask = 0x7FFFFFFF;

    private static readonly int _codeModulus = (int)Math.Pow(DecimalBase, AuthenticatorCodePolicy.CodeLength);

    private static readonly string _codeFormat = string.Create(
        CultureInfo.InvariantCulture,
        $"D{AuthenticatorCodePolicy.CodeLength}");

    private readonly ISecretProtector _secretProtector;

    public TotpTwoFactorProvider(ISecretProtector secretProtector)
    {
        ArgumentNullException.ThrowIfNull(secretProtector);

        _secretProtector = secretProtector;
    }

    public AuthenticatorKey CreateKey(string accountName)
    {
        ArgumentNullException.ThrowIfNull(accountName);

        byte[] secret = RandomNumberGenerator.GetBytes(SecretByteCount);
        string manualEntryKey = Base32Encoder.Encode(secret);
        string setupUri = BuildSetupUri(accountName, manualEntryKey);
        byte[] storedSecret = _secretProtector.Protect(secret);
        CryptographicOperations.ZeroMemory(secret);
        return new AuthenticatorKey(storedSecret, manualEntryKey, setupUri);
    }

    public long FindMatchingTimeStep(byte[] storedSecret, string code, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(storedSecret);
        ArgumentNullException.ThrowIfNull(code);
        if (now.Kind == DateTimeKind.Local)
        {
            throw new ArgumentException("The time of a second-factor code must be in UTC.", nameof(now));
        }

        byte[] secret = _secretProtector.Unprotect(storedSecret);
        try
        {
            long currentStep = GetTimeStep(now);
            return FindStepOfCode(secret, code, currentStep);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    private static string ComputeCode(byte[] secret, long step)
    {
        byte[] counter = new byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        byte[] hash = HMACSHA1.HashData(secret, counter);
        int offset = hash[^1] & OffsetMask;
        int truncatedHash = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset));
        int positiveHash = truncatedHash & PositiveMask;
        int codeNumber = positiveHash % _codeModulus;
        string code = codeNumber.ToString(_codeFormat, CultureInfo.InvariantCulture);
        return code;
    }

    private static long GetTimeStep(DateTime now)
    {
        var utcNow = DateTime.SpecifyKind(now, DateTimeKind.Utc);
        var utcMoment = new DateTimeOffset(utcNow);
        long unixSeconds = utcMoment.ToUnixTimeSeconds();
        long timeStep = unixSeconds / TimeStepSeconds;
        return timeStep;
    }

    private static string BuildSetupUri(string accountName, string manualEntryKey)
    {
        string escapedIssuer = Uri.EscapeDataString(Issuer);
        string escapedAccountName = Uri.EscapeDataString(accountName);
        string setupUri =
            $"otpauth://totp/{escapedIssuer}:{escapedAccountName}?secret={manualEntryKey}&issuer={escapedIssuer}";
        return setupUri;
    }

    private static long FindStepOfCode(byte[] secret, string code, long currentStep)
    {
        byte[] typedCode = Encoding.ASCII.GetBytes(code);
        long firstStep = currentStep - AcceptedStepDrift;
        long lastStep = currentStep + AcceptedStepDrift;
        for (long step = firstStep; step <= lastStep; step++)
        {
            if (IsCodeForStep(secret, typedCode, step))
            {
                return step;
            }
        }

        return ITwoFactorProvider.NoMatchingTimeStep;
    }

    private static bool IsCodeForStep(byte[] secret, byte[] typedCode, long step)
    {
        string expectedCode = ComputeCode(secret, step);
        byte[] expectedBytes = Encoding.ASCII.GetBytes(expectedCode);
        return CryptographicOperations.FixedTimeEquals(expectedBytes, typedCode);
    }
}
