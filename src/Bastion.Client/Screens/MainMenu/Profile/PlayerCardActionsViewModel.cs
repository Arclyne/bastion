using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Chat;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Screens.MainMenu.Friends.Roster;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class PlayerCardActionsViewModel : ViewModel
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(PlayerCardActionsViewModel));

    private static readonly IReadOnlyDictionary<FriendshipRejection, FriendRelationship> _relationshipsByRejection =
        new Dictionary<FriendshipRejection, FriendRelationship>
        {
            [FriendshipRejection.AlreadyFriends] = FriendRelationship.AlreadyFriends,
            [FriendshipRejection.RequestAlreadySent] = FriendRelationship.RequestSent,
        };

    private static readonly IReadOnlySet<FriendshipRejection> _outdatedCardRejections = new HashSet<FriendshipRejection>
    {
        FriendshipRejection.RequestNotFound,
        FriendshipRejection.PlayerNotFound,
    };

    private readonly LoggedInSession _session;
    private readonly IFriendClient _friends;
    private readonly IFriendDirectory _friendDirectory;
    private readonly TimeProvider _timeProvider;
    private string _friendCode = string.Empty;
    private int _callNumber;
    private bool _isWaitingForReload;
    private DateTimeOffset _nextChallengeTime;

    public PlayerCardActionsViewModel(
        LoggedInSession session,
        IFriendClient friends,
        IFriendDirectory friendDirectory,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(friends);
        ArgumentNullException.ThrowIfNull(friendDirectory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _session = session;
        _friends = friends;
        _friendDirectory = friendDirectory;
        _friendDirectory.FriendsChanged += HandleFriendsChanged;
        _timeProvider = timeProvider;
        Nickname = string.Empty;
        ErrorText = string.Empty;
        PresenceText = string.Empty;
        Relationship = FriendRelationship.OwnAccount;
    }

    public static TimeSpan PauseBeforeChallenge { get; } = TimeSpan.FromMilliseconds(500);

    public event EventHandler<ChallengeRequestedEventArgs>? ChallengeRequested;

    public event EventHandler<FriendRemovalRequestedEventArgs>? RemovalRequested;

    public event EventHandler? FriendshipChanged;

    public event EventHandler? RelationshipOutdated;

    public event EventHandler? SessionEnded;

    public int AnswerCount { get; private set; }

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
    public bool IsAddFriendShown => Relationship == FriendRelationship.None && !IsShownPlayerGuest;

    [DependsOn(nameof(IsAddFriendShown))]
    [DependsOn(nameof(IsBusy))]
    public bool CanAddFriend => IsAddFriendShown && !IsBusy;

    [DependsOn(nameof(Relationship))]
    public bool IsRequestSent => Relationship == FriendRelationship.RequestSent;

    [DependsOn(nameof(Relationship))]
    public bool IsAcceptShown => Relationship == FriendRelationship.RequestReceived;

    [DependsOn(nameof(IsAcceptShown))]
    [DependsOn(nameof(IsBusy))]
    public bool CanAcceptRequest => IsAcceptShown && !IsBusy;

    private bool IsDisconnected
    {
        get => Get<bool>();
        set => Set(value);
    }

    public string PresenceText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsFriend))]
    [DependsOn(nameof(PresenceText))]
    public bool IsPresenceShown => IsFriend && PresenceText.Length > 0;

    [DependsOn(nameof(IsFriend))]
    [DependsOn(nameof(IsDisconnected))]
    public bool CanChallenge => IsFriend && !IsDisconnected;

    [DependsOn(nameof(Relationship))]
    public bool IsFriend => Relationship == FriendRelationship.AlreadyFriends;

    public void Show(PlayerProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        bool wasRequestButtonShown = AreShown && !IsFriend;
        Nickname = profile.Owner.Nickname;
        _friendCode = profile.Owner.FriendCode;
        IsShownPlayerGuest = profile.Owner.IsGuest;
        Relationship = profile.Relationship;
        if (wasRequestButtonShown && IsFriend)
        {
            PauseChallenge();
        }

        if (!_isWaitingForReload || IsFriend)
        {
            ErrorText = string.Empty;
        }

        _isWaitingForReload = false;
        ReadPresence();
    }

    public void Hide()
    {
        Nickname = string.Empty;
        _friendCode = string.Empty;
        IsShownPlayerGuest = false;
        Relationship = FriendRelationship.OwnAccount;
        ErrorText = string.Empty;
        _callNumber++;
        IsBusy = false;
    }

    public async Task AddFriend()
    {
        if (!CanAddFriend)
        {
            return;
        }

        string friendCode = _friendCode;
        await RunFriendCall(() => SendFriendRequest(friendCode));
    }

    public async Task AcceptRequest()
    {
        if (!CanAcceptRequest)
        {
            return;
        }

        string friendCode = _friendCode;
        await RunFriendCall(() => AcceptFriendRequest(friendCode));
    }

    public void RequestChallenge()
    {
        if (!CanChallenge || _timeProvider.GetUtcNow() < _nextChallengeTime)
        {
            return;
        }

        var challengeRequest = new ChallengeRequestedEventArgs(CreateFriendTag());
        ChallengeRequested?.Invoke(this, challengeRequest);
    }

    public void EndFriendship(string friendCode)
    {
        ArgumentNullException.ThrowIfNull(friendCode);

        if (friendCode == _friendCode)
        {
            Relationship = FriendRelationship.None;
        }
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

    private void HandleFriendsChanged(object? sender, EventArgs e)
    {
        ReadPresence();
    }

    private void ReadPresence()
    {
        if (_friendDirectory.HasLoadFailed)
        {
            ShowPresence(PartnerPresence.NotFriend);
            return;
        }

        ConversationPresence presence = _friendDirectory.GetPresence(_friendCode);
        ShowPresence(presence.Presence);
    }

    private void ShowPresence(PartnerPresence presence)
    {
        IsDisconnected = presence == PartnerPresence.Disconnected;
        PresenceText = DescribePresence(presence);
    }

    private static string DescribePresence(PartnerPresence presence)
    {
        return presence switch
        {
            PartnerPresence.NotFriend => string.Empty,
            PartnerPresence.Connected => Strings.FriendsStatusInMenu,
            PartnerPresence.Disconnected => Strings.FriendsStatusOffline,
            _ => throw new ArgumentOutOfRangeException(nameof(presence), presence, "Unknown friend presence."),
        };
    }

    private PlayerTag CreateFriendTag()
    {
        return new PlayerTag(Nickname, _friendCode);
    }

    private async Task RunFriendCall(Func<FriendRelationship> friendCall)
    {
        _callNumber++;
        int callNumber = _callNumber;
        IsBusy = true;
        ErrorText = string.Empty;
        _isWaitingForReload = false;
        try
        {
            FriendRelationship relationship = await Task.Run(friendCall);
            ShowRelationship(callNumber, relationship);
            FriendshipChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (FriendshipRejectedException ex)
        {
            _logger.Warn($"The server turned down a friend action from the card. Rejection={ex.Rejection}", ex);
            ShowError(callNumber, FriendRejectionText.Describe(ex.Rejection));
            CorrectRelationship(callNumber, ex.Rejection);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The session ended during a friend action from the profile card.", ex);
            SessionEnded?.Invoke(this, EventArgs.Empty);
        }
        catch (ServerUnreachableException ex)
        {
            ReportFailure(callNumber, ex);
        }
        catch (ConnectionLostException ex)
        {
            ReportFailure(callNumber, ex);
        }
        catch (ServerErrorException ex)
        {
            ReportFailure(callNumber, ex);
        }
        finally
        {
            if (callNumber == _callNumber)
            {
                IsBusy = false;
            }
        }
    }

    private void CorrectRelationship(int callNumber, FriendshipRejection rejection)
    {
        if (_relationshipsByRejection.TryGetValue(rejection, out FriendRelationship relationship))
        {
            ShowRelationship(callNumber, relationship);
            FriendshipChanged?.Invoke(this, EventArgs.Empty);
        }

        if (_outdatedCardRejections.Contains(rejection))
        {
            FriendshipChanged?.Invoke(this, EventArgs.Empty);
            AskForReload(callNumber);
        }
    }

    private void AskForReload(int callNumber)
    {
        if (callNumber != _callNumber)
        {
            return;
        }

        _isWaitingForReload = true;
        RelationshipOutdated?.Invoke(this, EventArgs.Empty);
    }

    private void ShowRelationship(int callNumber, FriendRelationship relationship)
    {
        if (callNumber != _callNumber)
        {
            return;
        }

        AnswerCount++;
        PauseChallenge();
        Relationship = relationship;
    }

    private void PauseChallenge()
    {
        _nextChallengeTime = _timeProvider.GetUtcNow() + PauseBeforeChallenge;
    }

    private void ReportFailure(int callNumber, Exception cause)
    {
        _logger.Error("A friend action from the profile card could not be completed.", cause);
        ShowError(callNumber, Strings.PlayerCardActionFailure);
    }

    private void ShowError(int callNumber, string message)
    {
        if (callNumber != _callNumber)
        {
            return;
        }

        AnswerCount++;
        ErrorText = message;
    }
}
