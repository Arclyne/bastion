using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts.Profiles;

namespace Bastion.Client.Networking.Profiles;

public sealed class ProfileClient : IProfileClient
{
    private readonly IServiceChannel<IProfileService> _channel;

    public ProfileClient(IServiceChannel<IProfileService> channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        _channel = channel;
    }

    public EditableProfile GetEditableProfile(string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Func<IProfileService, ProfileContent> getEditableProfile =
            service => service.GetEditableProfile(sessionToken);
        ProfileContent content = Call(getEditableProfile);
        return ProfileContractTranslator.ToEditableProfile(content);
    }

    public EditableProfile SaveProfile(string sessionToken, EditableProfile profile)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(profile);

        var chosenContent = ProfileContractTranslator.ToProfileContent(profile);
        Func<IProfileService, ProfileContent> saveProfile =
            service => service.SaveProfile(sessionToken, chosenContent);
        ProfileContent savedContent = Call(saveProfile);
        return ProfileContractTranslator.ToEditableProfile(savedContent);
    }

    public PlayerProfile GetProfile(string sessionToken, string nickname)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(nickname);

        Func<IProfileService, PlayerProfileCard> getProfile = service => service.GetProfile(sessionToken, nickname);
        PlayerProfileCard card = Call(getProfile);
        return ProfileContractTranslator.ToPlayerProfile(card);
    }

    public string UploadPhoto(string sessionToken, byte[] photo)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(photo);

        Func<IProfileService, string> uploadPhoto = service => service.UploadPhoto(sessionToken, photo);
        return Call(uploadPhoto);
    }

    public void RemovePhoto(string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Action<IProfileService> removePhoto = service => service.RemovePhoto(sessionToken);
        Call(removePhoto);
    }

    public byte[] GetPhoto(string sessionToken, string nickname)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(nickname);

        Func<IProfileService, byte[]> getPhoto = service => service.GetPhoto(sessionToken, nickname);
        return Call(getPhoto);
    }

    private void Call(Action<IProfileService> operation)
    {
        Func<IProfileService, bool> completeOperation = service => CompleteOperation(operation, service);
        Call(completeOperation);
    }

    private static bool CompleteOperation(Action<IProfileService> operation, IProfileService service)
    {
        operation(service);
        return true;
    }

    private TResult Call<TResult>(Func<IProfileService, TResult> operation)
    {
        try
        {
            return _channel.Call(operation);
        }
        catch (CommunicationException ex)
        {
            throw ProfileContractTranslator.ToServiceCallException(ex);
        }
        catch (TimeoutException ex)
        {
            throw ProfileContractTranslator.ToServiceCallException(ex);
        }
    }
}
