using System;

namespace Bastion.Server.Application.Accounts;

public sealed class DuplicateAccountFieldException : Exception
{
    public DuplicateAccountFieldException(AccountUniqueField field)
        : base($"Another account already has this value. Field={field}")
    {
        Field = field;
    }

    public AccountUniqueField Field { get; }
}
