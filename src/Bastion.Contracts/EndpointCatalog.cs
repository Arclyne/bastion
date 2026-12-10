using System;

namespace Bastion.Contracts;

public static class EndpointCatalog
{
    public const string DefaultHost = "localhost";
    public const int DefaultPort = 8000;
    public const int FirstRegisteredPort = 1024;
    public const int LastRegisteredPort = 49151;
    public const int LargeMessageByteCount = 512 * 1024;
    public const string AccountsPath = "accounts";
    public const string TwoFactorPath = "twofactor";
    public const string AccountSettingsPath = "accountsettings";
    public const string ProfilesPath = "profiles";
    public const string MatchHistoryPath = "matchhistory";
    public const string ReportsPath = "reports";
    public const string RoomInvitationsPath = "roominvitations";
    public const string SessionsPath = "sessions";
    public const string ChatPath = "chat";
    public const string MatchmakingPath = "matchmaking";
    public const string MatchesPath = "matches";
    public const string FriendsPath = "friends";
    public const string ConversationsPath = "conversations";
    public const string RoomsPath = "rooms";
    public const string LeaderboardPath = "leaderboard";
    public const string RegistrationsPath = "registrations";

    private const string Scheme = "net.tcp";

    public static Uri CreateAddress(string host, int port, string path)
    {
        if (host is null)
        {
            throw new ArgumentNullException(nameof(host));
        }

        if (path is null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        var addressBuilder = new UriBuilder(Scheme, host, port, path);
        return addressBuilder.Uri;
    }

    public static bool IsRegisteredPort(int port)
    {
        return port >= FirstRegisteredPort && port <= LastRegisteredPort;
    }
}
