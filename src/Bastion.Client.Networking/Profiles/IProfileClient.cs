namespace Bastion.Client.Networking.Profiles;

public interface IProfileClient
{
    EditableProfile GetEditableProfile(string sessionToken);

    EditableProfile SaveProfile(string sessionToken, EditableProfile profile);

    PlayerProfile GetProfile(string sessionToken, string nickname);

    string ChangePhoto(string sessionToken, byte[] photo);

    void RemovePhoto(string sessionToken);

    byte[] GetPhoto(string sessionToken, string nickname);
}
