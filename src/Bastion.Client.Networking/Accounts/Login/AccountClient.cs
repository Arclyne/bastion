using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.Login;

namespace Bastion.Client.Networking.Accounts.Login;

public sealed class AccountClient : IAccountClient
{
    private const string IncompleteSessionMessage = "The server answered with a session without token or nickname.";

    private readonly IServiceChannel<IAccountService> _channel;

    public AccountClient(IServiceChannel<IAccountService> channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        _channel = channel;
    }

    public LoggedInSession LogIn(LoginCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        var playerCredentials = new PlayerCredentials
        {
            Identifier = credentials.Identifier,
            Password = credentials.Password,
        };
        ClientDevice device = CreateDevice();
        Func<IAccountService, PlayerSession> logIn = service => service.LogIn(playerCredentials, device);
        PlayerSession session = Call(logIn);
        return ToLoggedInSession(session);
    }

    public LoggedInSession CompleteLogIn(PendingVerification pendingVerification, string authenticatorCode)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);
        ArgumentNullException.ThrowIfNull(authenticatorCode);

        AuthenticatorAnswer answer = AccountContractTranslator.ToAnswer(pendingVerification, authenticatorCode);
        ClientDevice device = CreateDevice();
        Func<IAccountService, PlayerSession> completeLogIn = service => service.CompleteLogIn(answer, device);
        PlayerSession session = Call(completeLogIn);
        return ToLoggedInSession(session);
    }

    public void SendLoginEmailCode(PendingVerification pendingVerification)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);

        string verificationToken = pendingVerification.VerificationToken;
        ClientDevice device = CreateDevice();
        Action<IAccountService> sendEmailCode = service => service.SendLoginEmailCode(verificationToken, device);
        Call(sendEmailCode);
    }

    public LoggedInSession CompleteLogInWithEmailCode(PendingVerification pendingVerification, string emailCode)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);
        ArgumentNullException.ThrowIfNull(emailCode);

        EmailCodeAnswer answer = AccountContractTranslator.ToEmailAnswer(pendingVerification, emailCode);
        ClientDevice device = CreateDevice();
        Func<IAccountService, PlayerSession> completeLogIn = service => service.CompleteLogInWithEmailCode(
            answer,
            device);
        PlayerSession session = Call(completeLogIn);
        return ToLoggedInSession(session);
    }

    public void AbandonLogIn(PendingVerification pendingVerification)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);

        string verificationToken = pendingVerification.VerificationToken;
        ClientDevice device = CreateDevice();
        Action<IAccountService> abandonLogIn = service => service.AbandonLogIn(verificationToken, device);
        Call(abandonLogIn);
    }

    public LoggedInSession EnterAsGuest()
    {
        ClientDevice device = CreateDevice();
        Func<IAccountService, PlayerSession> enterAsGuest = service => service.EnterAsGuest(device);
        PlayerSession session = Call(enterAsGuest);
        return ToLoggedInSession(session);
    }

    private static ClientDevice CreateDevice()
    {
        string fingerprint = DeviceIdentity.GetFingerprint();
        string clientVersion = DeviceIdentity.GetClientVersion();
        var device = new ClientDevice
        {
            DeviceFingerprint = fingerprint,
            ClientVersion = clientVersion,
        };
        return device;
    }

    private TResult Call<TResult>(Func<IAccountService, TResult> operation)
    {
        try
        {
            return _channel.Call(operation);
        }
        catch (CommunicationException ex)
        {
            throw AccountContractTranslator.ToServiceCallException(ex);
        }
        catch (TimeoutException ex)
        {
            throw AccountContractTranslator.ToServiceCallException(ex);
        }
    }

    private void Call(Action<IAccountService> operation)
    {
        Func<IAccountService, bool> completeOperation = service => CompleteOperation(operation, service);
        Call(completeOperation);
    }

    private static bool CompleteOperation(Action<IAccountService> operation, IAccountService service)
    {
        operation(service);
        return true;
    }

    private static LoggedInSession ToLoggedInSession(PlayerSession session)
    {
        string token = session.Token ?? string.Empty;
        string nickname = session.Nickname ?? string.Empty;
        string preferredLanguage = session.PreferredLanguage ?? string.Empty;
        try
        {
            var loggedInSession = new LoggedInSession(token, nickname, preferredLanguage)
            {
                IsGuest = session.IsGuest,
            };
            return loggedInSession;
        }
        catch (ArgumentException ex)
        {
            throw new ServerErrorException(IncompleteSessionMessage, ex);
        }
    }
}
