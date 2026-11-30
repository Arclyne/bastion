using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Profile;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Friends;

public sealed class FriendActionsViewModel : ViewModel
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(FriendActionsViewModel));

    private readonly LoggedInSession _session;
    private readonly IFriendClient _friends;
    private string _friendCode;

    public FriendActionsViewModel(LoggedInSession session, IFriendClient friends)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(friends);

        _session = session;
        _friends = friends;
        _friendCode = string.Empty;
        Nickname = string.Empty;
        DialogTitle = string.Empty;
        DialogMessage = string.Empty;
        ErrorText = string.Empty;
    }

    public string Nickname
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsMenuOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsFriendConnected
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsDialogOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string DialogTitle
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string DialogMessage
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string ErrorText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(ErrorText))]
    public bool HasError => ErrorText.Length > 0;

    private bool IsRemoving
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsRemoving))]
    public bool CanConfirm => !IsRemoving;

    public event EventHandler<FriendRemovedEventArgs>? FriendRemoved;

    public event EventHandler<MessageRequestedEventArgs>? MessageRequested;

    public event EventHandler<ChallengeRequestedEventArgs>? ChallengeRequested;

    public event EventHandler<ProfileRequestedEventArgs>? ProfileRequested;

    public void OpenMenu(FriendRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);

        _friendCode = row.FriendCode;
        Nickname = row.Nickname;
        IsFriendConnected = row.IsConnected;
        IsDialogOpen = false;
        IsMenuOpen = true;
    }

    public void OpenRemoval(PlayerTag friend)
    {
        ArgumentNullException.ThrowIfNull(friend);

        _friendCode = friend.FriendCode;
        Nickname = friend.Nickname;
        AskRemoval();
    }

    public void RequestProfile()
    {
        IsMenuOpen = false;
        var profileRequest = new ProfileRequestedEventArgs(Nickname);
        ProfileRequested?.Invoke(this, profileRequest);
    }

    public void RequestMessage()
    {
        IsMenuOpen = false;
        var friend = new PlayerTag(Nickname, _friendCode);
        var messageRequest = new MessageRequestedEventArgs(friend);
        OnMessageRequested(messageRequest);
    }

    public void RequestChallenge()
    {
        if (!IsFriendConnected)
        {
            return;
        }

        IsMenuOpen = false;
        var friend = new PlayerTag(Nickname, _friendCode);
        var challengeRequest = new ChallengeRequestedEventArgs(friend);
        ChallengeRequested?.Invoke(this, challengeRequest);
    }

    public void AskRemoval()
    {
        DialogTitle = string.Format(CultureInfo.CurrentCulture, Strings.FriendsRemoveTitleFormat, Nickname);
        DialogMessage = string.Format(CultureInfo.CurrentCulture, Strings.FriendsRemoveMessageFormat, Nickname);
        ErrorText = string.Empty;
        IsMenuOpen = false;
        IsDialogOpen = true;
    }

    public void CloseAll()
    {
        IsMenuOpen = false;
        IsDialogOpen = false;
    }

    public async Task ConfirmRemoval()
    {
        if (IsRemoving)
        {
            return;
        }

        string friendCode = _friendCode;
        IsRemoving = true;
        ErrorText = string.Empty;
        try
        {
            await Task.Run(() => _friends.RemoveFriend(_session.Token, friendCode));
            CompleteRemoval(friendCode);
        }
        catch (FriendshipRejectedException ex)
        {
            _logger.Warn($"The server turned down the friend removal. Rejection={ex.Rejection}", ex);
            ApplyRemovalRejection(friendCode, ex.Rejection);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The friend removal was turned down because the session is no longer valid.", ex);
            ErrorText = Strings.FriendsRemoveFailed;
        }
        catch (ServerUnreachableException ex)
        {
            ReportRemovalFailure(ex);
        }
        catch (ConnectionLostException ex)
        {
            ReportRemovalFailure(ex);
        }
        catch (ServerErrorException ex)
        {
            ReportRemovalFailure(ex);
        }
        finally
        {
            IsRemoving = false;
        }
    }

    private void OnMessageRequested(MessageRequestedEventArgs e)
    {
        MessageRequested?.Invoke(this, e);
    }

    private void CompleteRemoval(string friendCode)
    {
        IsDialogOpen = false;
        var removal = new FriendRemovedEventArgs(friendCode);
        OnFriendRemoved(removal);
    }

    private void OnFriendRemoved(FriendRemovedEventArgs e)
    {
        FriendRemoved?.Invoke(this, e);
    }

    private void ApplyRemovalRejection(string friendCode, FriendshipRejection rejection)
    {
        if (rejection == FriendshipRejection.GuestAccount)
        {
            ErrorText = FriendRejectionText.Describe(rejection);
            return;
        }

        CompleteRemoval(friendCode);
    }

    private void ReportRemovalFailure(Exception cause)
    {
        _logger.Error("The friend could not be removed.", cause);
        ErrorText = Strings.FriendsRemoveFailed;
    }
}
