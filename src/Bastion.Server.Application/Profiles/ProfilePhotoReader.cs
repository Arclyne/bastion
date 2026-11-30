using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Profiles;

namespace Bastion.Server.Application.Profiles;

public static class ProfilePhotoReader
{
    public static string ReadPhotoId(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);

        string? fileName = account.PhotoFileName;
        return fileName is null ? string.Empty : ProfilePhotoPolicy.ToPhotoId(fileName);
    }
}
