using System.ServiceModel;
using Bastion.Contracts.Sessions;

namespace Bastion.Contracts.Profiles;

/// <summary>
/// Reads and saves what other players see of the logged-in player, the icon or the photo and the links to social
/// networks, and reads the profile card and the photo of any player. A photo, when there is one, is shown in place of
/// the icon; its id changes with every new photo, so a client can keep the bytes it already read.
/// </summary>
[ServiceContract]
public interface IProfileService
{
    /// <summary>
    /// Reads the icon and the links of the logged-in player, the links in the order they are shown.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <returns>The current icon and links of the player.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="ProfileRejectedFault"/>: the account is a guest, which has no profile to edit.
    /// </exception>
    /// <exception cref="FaultException">The server could not read the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(ProfileRejectedFault))]
    ProfileContent GetEditableProfile(string? sessionToken);

    /// <summary>
    /// Checks the icon and the links again and saves them: the links replace the ones the player had, in the order
    /// received. Nothing is saved if any of them is rejected. When two devices save at the same time, the last one
    /// stays.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="profile">The icon and the links the player chose.</param>
    /// <returns>The profile as it was saved.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="ProfileRejectedFault"/>: the account is a guest, the icon is not a predefined one, there are
    /// more than four links, or a link is not the address of a profile in one of the accepted social networks; the
    /// detail says which links.
    /// </exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(ProfileRejectedFault))]
    ProfileContent SaveProfile(string? sessionToken, ProfileContent? profile);

    /// <summary>
    /// Reads the profile card of the player with the given nickname: the icon, the links, the record in each active
    /// game mode and how the viewer is related to that player. A guest has no links and no records. The card of another
    /// player also has the score between both over every finished match they played together, ranked or not, and the
    /// most recent of those matches.
    /// </summary>
    /// <param name="sessionToken">The token of the viewer's open session.</param>
    /// <param name="nickname">The nickname of the player whose card is shown; it can be the viewer's own.</param>
    /// <returns>The profile card of the player.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="ProfileRejectedFault"/>: the viewer's account is a guest, or no active player has that nickname.
    /// </exception>
    /// <exception cref="FaultException">The server could not read the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(ProfileRejectedFault))]
    PlayerProfileCard GetProfile(string? sessionToken, string? nickname);

    /// <summary>
    /// Checks the photo again and keeps it in place of the icon, which stays saved. The photo the player had before is
    /// deleted. When two devices change it at the same time, the last one stays.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="photo">A square PNG of the size the server expects, already cut and scaled by the client.</param>
    /// <returns>The id of the new photo.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="ProfileRejectedFault"/>: the account is a guest, or the photo is not a whole PNG of the expected
    /// size or is larger than allowed.
    /// </exception>
    /// <exception cref="FaultException">The server could not save the photo or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(ProfileRejectedFault))]
    string ChangePhoto(string? sessionToken, byte[]? photo);

    /// <summary>
    /// Stops showing the photo of the logged-in player, who sees the saved icon again. A player without a photo keeps
    /// it that way.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="ProfileRejectedFault"/>: the account is a guest, which has no profile to edit.
    /// </exception>
    /// <exception cref="FaultException">The server could not write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(ProfileRejectedFault))]
    void RemovePhoto(string? sessionToken);

    /// <summary>
    /// Reads the photo of the player with the given nickname. Guests can look too.
    /// </summary>
    /// <param name="sessionToken">The token of the viewer's open session.</param>
    /// <param name="nickname">The nickname of the player whose photo is shown; it can be the viewer's own.</param>
    /// <returns>The bytes of the PNG photo.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="ProfileRejectedFault"/>: no active player has that nickname, or the player has no photo.
    /// </exception>
    /// <exception cref="FaultException">The server could not read the database or the photo file.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(ProfileRejectedFault))]
    byte[] GetPhoto(string? sessionToken, string? nickname);
}
