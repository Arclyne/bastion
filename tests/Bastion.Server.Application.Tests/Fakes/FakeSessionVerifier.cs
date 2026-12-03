using System;
using System.Collections.Generic;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeSessionVerifier : ISessionVerifier
{
    private readonly Dictionary<string, ConnectedPlayer> _players;
    private readonly Dictionary<string, PlayerIdentity> _identities;
    private readonly HashSet<string> _guestTokens;

    public FakeSessionVerifier()
    {
        _players = [];
        _identities = [];
        _guestTokens = [];
    }

    public void Add(string sessionToken, ConnectedPlayer player)
    {
        _players[sessionToken] = player;
    }

    public void Add(string sessionToken, PlayerIdentity identity)
    {
        _players[sessionToken] = new ConnectedPlayer(identity.AccountId, identity.Nickname);
        _identities[sessionToken] = identity;
    }

    public void AddGuest(string sessionToken)
    {
        _guestTokens.Add(sessionToken);
    }

    public ConnectedPlayer Verify(string sessionToken, DateTime now)
    {
        return _players.GetValueOrDefault(sessionToken) ?? throw new InvalidSessionException();
    }

    public PlayerIdentity VerifyIdentity(string sessionToken, DateTime now)
    {
        return _identities.GetValueOrDefault(sessionToken) ?? throw new InvalidSessionException();
    }

    public ConnectedPlayer VerifyRegistered(string sessionToken, DateTime now)
    {
        if (_guestTokens.Contains(sessionToken))
        {
            throw new GuestAccountException();
        }

        return Verify(sessionToken, now);
    }

    public PlayerIdentity VerifyRegisteredIdentity(string sessionToken, DateTime now)
    {
        if (_guestTokens.Contains(sessionToken))
        {
            throw new GuestAccountException();
        }

        return VerifyIdentity(sessionToken, now);
    }
}
