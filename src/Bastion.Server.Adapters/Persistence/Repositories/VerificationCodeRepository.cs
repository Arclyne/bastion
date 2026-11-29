using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Adapters.Persistence.Repositories;

public sealed class VerificationCodeRepository : IVerificationCodeRepository
{
    private readonly BastionDbContext _context;

    public VerificationCodeRepository(BastionDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public void Add(VerificationCode verificationCode)
    {
        ArgumentNullException.ThrowIfNull(verificationCode);

        _context.VerificationCodes.Add(verificationCode);
    }

    public Lookup<VerificationCode> FindPending(byte[] codeHash, VerificationPurpose purpose)
    {
        ArgumentNullException.ThrowIfNull(codeHash);

        IQueryable<VerificationCode> pendingCodes = _context.VerificationCodes
            .Where(verificationCode => verificationCode.CodeHash == codeHash)
            .Where(verificationCode => verificationCode.Purpose == purpose)
            .Where(verificationCode => verificationCode.Status == VerificationStatus.Pending);
        VerificationCode? pendingCode = pendingCodes.FirstOrDefault();
        return Lookup.FromNullable(pendingCode, $"Search=CodeHash; Purpose={purpose}");
    }

    public IReadOnlyList<VerificationCode> ListPending(int accountId, VerificationPurpose purpose)
    {
        IQueryable<VerificationCode> pendingCodes = _context.VerificationCodes
            .Where(verificationCode => verificationCode.AccountId == accountId)
            .Where(verificationCode => verificationCode.Purpose == purpose)
            .Where(verificationCode => verificationCode.Status == VerificationStatus.Pending);
        IReadOnlyList<VerificationCode> foundCodes = [.. pendingCodes];
        return foundCodes;
    }
}
