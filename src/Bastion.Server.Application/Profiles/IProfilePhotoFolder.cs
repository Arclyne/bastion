using Bastion.Domain.Common;

namespace Bastion.Server.Application.Profiles;

public interface IProfilePhotoFolder
{
    void Write(string fileName, byte[] photo);

    Lookup<byte[]> Read(string fileName);

    void Delete(string fileName);
}
