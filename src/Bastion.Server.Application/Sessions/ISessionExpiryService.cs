using System;

namespace Bastion.Server.Application.Sessions;

/// <summary>
/// Closes the sessions whose token has expired, as a player who stops playing never closes them.
/// </summary>
public interface ISessionExpiryService
{
    /// <summary>
    /// Closes every open session that has expired and records each one in the access log, both at the moment its token
    /// expired. Then it cuts the notifications of those sessions; the other sessions of the account stay open.
    /// </summary>
    /// <param name="now">The current UTC time, compared with the expiry of each open session.</param>
    void CloseExpiredSessions(DateTime now);
}
