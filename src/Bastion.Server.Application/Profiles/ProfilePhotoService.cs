using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Domain.Profiles;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Profiles;

/// <inheritdoc/>
public sealed class ProfilePhotoService : IProfilePhotoService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(ProfilePhotoService));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IProfilePhotoFolder _photoFolder;

    public ProfilePhotoService(
        IUnitOfWork unitOfWork,
        ISessionVerifier sessionVerifier,
        IProfilePhotoFolder photoFolder)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(photoFolder);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
        _photoFolder = photoFolder;
    }

    /// <inheritdoc/>
    public string ChangePhoto(SessionAttempt attempt, byte[] photo)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(photo);

        PlayerIdentity player = _sessionVerifier.VerifyRegisteredIdentity(attempt.SessionToken, attempt.OccurredAt);
        byte[] rebuiltPhoto = RebuildPhoto(photo, attempt.Connection, player.AccountId);
        Account account = FindAccount(player.AccountId);
        string? previousFileName = account.PhotoFileName;
        var photoGuid = Guid.NewGuid();
        string fileName = ProfilePhotoPolicy.CreateFileName(photoGuid);
        _photoFolder.Write(fileName, rebuiltPhoto);
        SavePhotoName(account, fileName);
        DeletePhotoFile(account.AccountId, previousFileName);
        _logger.Info($"Profile photo saved. AccountId={account.AccountId}; ByteCount={rebuiltPhoto.Length}");
        return ProfilePhotoPolicy.ToPhotoId(fileName);
    }

    /// <inheritdoc/>
    public void RemovePhoto(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        PlayerIdentity player = _sessionVerifier.VerifyRegisteredIdentity(sessionToken, now);
        Account account = FindAccount(player.AccountId);
        string? previousFileName = account.PhotoFileName;
        if (previousFileName is null)
        {
            return;
        }

        account.RemovePhoto();
        _unitOfWork.SaveChanges();
        DeletePhotoFile(account.AccountId, previousFileName);
        _logger.Info($"Profile photo removed. AccountId={account.AccountId}");
    }

    /// <inheritdoc/>
    public byte[] GetPhoto(string sessionToken, string nickname, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(nickname);

        _sessionVerifier.VerifyIdentity(sessionToken, now);
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindByNickname(nickname);
        if (!foundAccount.IsFound || foundAccount.GetValue().AccountStatus != AccountStatus.Active)
        {
            throw new ProfileRejectedException(ProfileRejection.PlayerNotFound, []);
        }

        Account account = foundAccount.GetValue();
        string fileName = account.PhotoFileName
            ?? throw new ProfileRejectedException(ProfileRejection.NoPhoto, []);

        Lookup<byte[]> foundPhoto = _photoFolder.Read(fileName);
        if (!foundPhoto.IsFound)
        {
            _logger.Warn($"The account points to a photo file that is not in the folder. AccountId={account.AccountId}");
            throw new ProfileRejectedException(ProfileRejection.NoPhoto, []);
        }

        Lookup<byte[]> rebuiltPhoto = ProfilePhotoPolicy.Rebuild(foundPhoto.GetValue());
        if (!rebuiltPhoto.IsFound)
        {
            _logger.Error($"A file in the photo folder is not a whole photo. AccountId={account.AccountId}");
            throw new ProfileRejectedException(ProfileRejection.NoPhoto, []);
        }

        return rebuiltPhoto.GetValue();
    }

    private static byte[] RebuildPhoto(byte[] photo, ClientConnection connection, int accountId)
    {
        Lookup<byte[]> rebuiltPhoto = ProfilePhotoPolicy.Rebuild(photo);
        if (rebuiltPhoto.IsFound)
        {
            return rebuiltPhoto.GetValue();
        }

        _logger.Warn(
            $"A photo that the client should have rejected reached the server. AccountId={accountId}; " +
            $"ByteCount={photo.Length}; ClientVersion={connection.ClientVersion}; IpAddress={connection.IpAddress}");
        throw new ProfileRejectedException(ProfileRejection.InvalidPhoto, []);
    }

    private Account FindAccount(int accountId)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(accountId);
        return foundAccount.GetValue();
    }

    private void SavePhotoName(Account account, string fileName)
    {
        bool isSaved = false;
        try
        {
            account.ChangePhoto(fileName);
            _unitOfWork.SaveChanges();
            isSaved = true;
        }
        finally
        {
            if (!isSaved)
            {
                DeletePhotoFile(account.AccountId, fileName);
            }
        }
    }

    private void DeletePhotoFile(int accountId, string? fileName)
    {
        if (fileName is null)
        {
            return;
        }

        try
        {
            _photoFolder.Delete(fileName);
        }
        catch (ProfilePhotoFolderException ex)
        {
            _logger.Warn($"A profile photo that is no longer shown could not be deleted. AccountId={accountId}", ex);
        }
    }
}
