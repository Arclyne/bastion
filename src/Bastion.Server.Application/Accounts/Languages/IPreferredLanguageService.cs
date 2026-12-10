using System;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Accounts.Languages;

/// <summary>
/// Saves the language a logged-in player wants the game in, so every device the player logs in from shows it.
/// </summary>
public interface IPreferredLanguageService
{
    /// <summary>
    /// Saves a supported language as the preferred language of the player's account.
    /// </summary>
    /// <param name="attempt">
    /// The session token of the player, the connection it came from and the time of the request.
    /// </param>
    /// <param name="languageCode">The language code, one of the codes the game supports.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="attempt"/> or <paramref name="languageCode"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="UnsupportedLanguageException">The game does not offer the language.</exception>
    void ChangePreferredLanguage(SessionAttempt attempt, string languageCode);
}
