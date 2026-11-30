using System;
using System.Collections.Generic;
using Bastion.Domain.Common;
using Bastion.Server.Application.Profiles;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeProfilePhotoFolder : IProfilePhotoFolder
{
    public FakeProfilePhotoFolder()
    {
        PhotosByFileName = [];
    }

    public Dictionary<string, byte[]> PhotosByFileName { get; }

    public ProfilePhotoFolderException? WriteFailure { get; set; }

    public ProfilePhotoFolderException? DeleteFailure { get; set; }

    public void Write(string fileName, byte[] photo)
    {
        if (WriteFailure is not null)
        {
            throw WriteFailure;
        }

        PhotosByFileName.Add(fileName, photo);
    }

    public Lookup<byte[]> Read(string fileName)
    {
        byte[]? photo = PhotosByFileName.GetValueOrDefault(fileName);
        return Lookup.FromNullable(photo, $"FileName={fileName}");
    }

    public void Delete(string fileName)
    {
        if (DeleteFailure is not null)
        {
            throw DeleteFailure;
        }

        PhotosByFileName.Remove(fileName);
    }
}
