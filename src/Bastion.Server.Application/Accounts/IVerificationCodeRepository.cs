using System.Collections.Generic;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;

namespace Bastion.Server.Application.Accounts;

public interface IVerificationCodeRepository
{
    void Add(VerificationCode verificationCode);

    Lookup<VerificationCode> FindPending(byte[] codeHash, VerificationPurpose purpose);

    IReadOnlyList<VerificationCode> ListPending(int accountId, VerificationPurpose purpose);
}
