using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeVerificationCodeRepository : IVerificationCodeRepository
{
    public FakeVerificationCodeRepository()
    {
        VerificationCodes = [];
    }

    public List<VerificationCode> VerificationCodes { get; }

    public void Add(VerificationCode verificationCode)
    {
        VerificationCodes.Add(verificationCode);
    }

    public Lookup<VerificationCode> FindPending(byte[] codeHash, VerificationPurpose purpose)
    {
        VerificationCode? pendingCode = VerificationCodes.Find(code => IsPendingMatch(code, codeHash, purpose));
        return Lookup.FromNullable(pendingCode, "Search=CodeHash");
    }

    public IReadOnlyList<VerificationCode> ListPending(int accountId, VerificationPurpose purpose)
    {
        IEnumerable<VerificationCode> pendingCodes = VerificationCodes
            .Where(code => code.AccountId == accountId)
            .Where(code => code.Purpose == purpose)
            .Where(code => code.Status == VerificationStatus.Pending);
        IReadOnlyList<VerificationCode> foundCodes = [.. pendingCodes];
        return foundCodes;
    }

    private static bool IsPendingMatch(VerificationCode code, byte[] codeHash, VerificationPurpose purpose)
    {
        bool isSameHash = code.CodeHash.SequenceEqual(codeHash);
        bool isPending = code.Status == VerificationStatus.Pending;
        return isSameHash && code.Purpose == purpose && isPending;
    }
}
