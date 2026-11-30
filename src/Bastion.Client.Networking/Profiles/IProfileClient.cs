namespace Bastion.Client.Networking.Profiles;

public interface IProfileClient
{
    EditableProfile GetEditableProfile(string sessionToken);

    EditableProfile SaveProfile(string sessionToken, EditableProfile profile);

    PlayerProfile GetProfile(string sessionToken, string nickname);
}
