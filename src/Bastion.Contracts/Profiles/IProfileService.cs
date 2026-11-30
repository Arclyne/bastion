using System.ServiceModel;
using Bastion.Contracts.Sessions;

namespace Bastion.Contracts.Profiles;

/// <summary>
/// Reads and saves what other players see of the logged-in player, the icon and the links to social networks, and
/// reads the profile card of any player.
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
    /// received. Nothing is saved if any of them is rejected.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="profile">The icon and the links the player chose.</param>
    /// <returns>The profile as it was saved.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="ProfileRejectedFault"/>: the account is a guest, the icon is not a predefined one, there are
    /// more than four links, or a link is not a full web address or uses a link shortener; the detail says which
    /// links.
    /// </exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(ProfileRejectedFault))]
    ProfileContent SaveProfile(string? sessionToken, ProfileContent? profile);

    /// <summary>
    /// Reads the profile card of the player with the given nickname: the icon, the links, the record in each active
    /// game mode and how the viewer is related to that player. A guest has no links and no records.
    /// </summary>
    /// <param name="sessionToken">The token of the viewer's open session; guests can view profiles too.</param>
    /// <param name="nickname">The nickname of the player whose card is shown; it can be the viewer's own.</param>
    /// <returns>The profile card of the player.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="ProfileRejectedFault"/>: no active player has that nickname.
    /// </exception>
    /// <exception cref="FaultException">The server could not read the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(ProfileRejectedFault))]
    PlayerProfileCard GetProfile(string? sessionToken, string? nickname);
}
