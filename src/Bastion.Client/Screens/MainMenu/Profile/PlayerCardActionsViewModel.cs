using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Screens.MainMenu.Friends.Roster;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class PlayerCardActionsViewModel : ViewModel
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(PlayerCardActionsViewModel));

    private readonly LoggedInSession _session;
    private readonly IFriendClient _friends;
    private string _friendCode = string.Empty;

    public PlayerCardActionsViewModel(LoggedInSession session, IFriendClient friends)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(friends);

        _session = session;
        _friends = friends;
        Nickname = string.Empty;
        ErrorText = string.Empty;
        Relationship = FriendRelationship.OwnAccount;
    }

    public event EventHandler<ChallengeRequestedEventArgs>? ChallengeRequested;

    public event EventHandler<FriendRemovalRequestedEventArgs>? RemovalRequested;

    public event EventHandler? SessionEnded;

    public string Nickname
    {
        get => Get<string>();
        private set => Set(value);
    }

    public FriendRelationship Relationship
    {
        get => Get<FriendRelationship>();
        private set => Set(value);
    }

    public bool IsShownPlayerGuest
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsBusy
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string ErrorText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(ErrorText))]
    public bool HasError => ErrorText.Length > 0;

    [DependsOn(nameof(Relationship))]
    public bool AreShown => Relationship != FriendRelationship.OwnAccount;

    [DependsOn(nameof(Relationship))]
    [DependsOn(nameof(IsShownPlayerGuest))]
    [DependsOn(nameof(IsBusy))]
    public bool CanAddFriend => Relationship == FriendRelationship.None && !IsShownPlayerGuest && !IsBusy;

    [DependsOn(nameof(Relationship))]
    public bool IsRequestSent => Relationship == FriendRelationship.RequestSent;

    [DependsOn(nameof(Relationship))]
    [DependsOn(nameof(IsBusy))]
    public bool CanAcceptRequest => Relationship == FriendRelationship.RequestReceived && !IsBusy;

    [DependsOn(nameof(Relationship))]
    public bool IsFriend => Relationship == FriendRelationship.AlreadyFriends;

    public void Show(PlayerProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        Nickname = profile.Owner.Nickname;
        _friendCode = profile.Owner.FriendCode;
        IsShownPlayerGuest = profile.Owner.IsGuest;
        Relationship = profile.Relationship;
        ErrorText = string.Empty;
    }

    public void Hide()
    {
        Nickname = string.Empty;
        _friendCode = string.Empty;
        IsShownPlayerGuest = false;
        Relationship = FriendRelationship.OwnAccount;
        ErrorText = string.Empty;
    }

    public async Task AddFriend()
    {
        if (!CanAddFriend)
        {
            return;
        }

        string friendCode = _friendCode;
        await RunFriendCall(friendCode, () => SendFriendRequest(friendCode));
    }

    public async Task AcceptRequest()
    {
        if (!CanAcceptRequest)
        {
            return;
        }

        string friendCode = _friendCode;
        await RunFriendCall(friendCode, () => AcceptFriendRequest(friendCode));
    }

    public void RequestChallenge()
    {
        if (!IsFriend)
        {
            return;
        }

        var challengeRequest = new ChallengeRequestedEventArgs(CreateFriendTag());
        ChallengeRequested?.Invoke(this, challengeRequest);
    }

    public void RequestRemoval()
    {
        if (!IsFriend)
        {
            return;
        }

        var removalRequest = new FriendRemovalRequestedEventArgs(CreateFriendTag());
        RemovalRequested?.Invoke(this, removalRequest);
    }

    private static FriendRelationship ToRelationship(FriendRequestOutcome outcome)
    {
        return outcome == FriendRequestOutcome.FriendshipStarted
            ? FriendRelationship.AlreadyFriends
            : FriendRelationship.RequestSent;
    }

    private FriendRelationship SendFriendRequest(string friendCode)
    {
        FriendRequestOutcome outcome = _friends.SendFriendRequest(_session.Token, friendCode);
        return ToRelationship(outcome);
    }

    private FriendRelationship AcceptFriendRequest(string friendCode)
    {
        _friends.AcceptFriendRequest(_session.Token, friendCode);
        return FriendRelationship.AlreadyFriends;
    }

    private PlayerTag CreateFriendTag()
    {
        return new PlayerTag(Nickname, _friendCode);
    }

    private async Task RunFriendCall(string friendCode, Func<FriendRelationship> friendCall)
    {
        IsBusy = true;
        ErrorText = string.Empty;
        try
        {
            FriendRelationship relationship = await Task.Run(friendCall);
            if (friendCode == _friendCode)
            {
                Relationship = relationship;
            }
        }
        catch (FriendshipRejectedException ex)
        {
            _logger.Warn($"The server turned down a friend action from the card. Rejection={ex.Rejection}", ex);
            ErrorText = FriendRejectionText.Describe(ex.Rejection);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The session ended during a friend action from the profile card.", ex);
            SessionEnded?.Invoke(this, EventArgs.Empty);
        }
        catch (ServerUnreachableException ex)
        {
            ReportFailure(ex);
        }
        catch (ConnectionLostException ex)
        {
            ReportFailure(ex);
        }
        catch (ServerErrorException ex)
        {
            ReportFailure(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ReportFailure(Exception cause)
    {
        _logger.Error("A friend action from the profile card could not be completed.", cause);
        ErrorText = Strings.PlayerCardActionFailure;
    }
}
