using System;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Friends.Search;

namespace Bastion.Server.Application.Accounts.Guests;

/// <summary>
/// Lets a person play without registering: creates a guest account named after the next number of the guest
/// sequence, opens its session and records the entry in the access log. A guest has no email, password or terms, and
/// can only join a private room by its code.
/// </summary>
public interface IGuestEntryService
{
    /// <summary>
    /// Creates a guest account and opens its session in one transaction, so neither exists without the other. An
    /// address can enter as a guest twenty times in sixty minutes; entries are handled one at a time so that requests
    /// sent together cannot go past that limit. The guest number is taken only after that check, and a number taken by
    /// an entry that fails is not used again.
    /// </summary>
    /// <param name="connection">The address, device and client version the guest enters from.</param>
    /// <param name="now">The time of the entry, in UTC.</param>
    /// <returns>
    /// The token of the new session, with the guest nickname, the default language and the mark of a guest account.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is null.</exception>
    /// <exception cref="OutdatedClientException">
    /// The client is older than the oldest version the server accepts; the exception says which one that is. The access
    /// log records the rejection without an account.
    /// </exception>
    /// <exception cref="GuestEntryRejectedException">
    /// The address reached the limit of guest entries; the exception says how many minutes are left until it can
    /// enter again.
    /// </exception>
    /// <exception cref="FriendCodeUnavailableException">
    /// No free friend code was found, or another account took the drawn code while the guest was being saved.
    /// </exception>
    /// <exception cref="DuplicateAccountFieldException">
    /// Another account already has the guest nickname, which only happens when the guest sequence was restarted.
    /// </exception>
    LoggedInPlayer EnterAsGuest(ClientConnection connection, DateTime now);
}
