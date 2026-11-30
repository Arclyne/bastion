using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Networking.Sessions;
using Bastion.Domain.Moderation;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.Reports;

public sealed class ReportDialogViewModel : ViewModel
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(ReportDialogViewModel));

    private readonly LoggedInSession _session;
    private readonly IReportClient _reports;
    private string _reportedNickname = string.Empty;
    private ReportEvidence _evidence = new ReportEvidence(MatchId: null, IsFromRoom: false);

    public ReportDialogViewModel(LoggedInSession session, IReportClient reports)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(reports);

        _session = session;
        _reports = reports;
        Reasons =
        [
            new ReportReasonOptionViewModel(
                ReportedConduct.OffensiveLanguage,
                Strings.ReportReasonOffensiveLanguage,
                Strings.ReportReasonOffensiveLanguageHint),
            new ReportReasonOptionViewModel(
                ReportedConduct.Harassment,
                Strings.ReportReasonHarassment,
                Strings.ReportReasonHarassmentHint),
            new ReportReasonOptionViewModel(
                ReportedConduct.InappropriateName,
                Strings.ReportReasonInappropriateName,
                Strings.ReportReasonInappropriateNameHint),
            new ReportReasonOptionViewModel(
                ReportedConduct.Cheating,
                Strings.ReportReasonCheating,
                Strings.ReportReasonCheatingHint),
            new ReportReasonOptionViewModel(
                ReportedConduct.UnsportsmanlikeConduct,
                Strings.ReportReasonUnsportsmanlikeConduct,
                Strings.ReportReasonUnsportsmanlikeConductHint),
        ];
        TitleText = string.Empty;
        OriginText = string.Empty;
        EvidenceText = string.Empty;
        DescriptionText = string.Empty;
        DescriptionErrorText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.ReportDescriptionTooLongFormat,
            ReportPolicy.MaximumDescriptionLength);
        ReasonErrorText = string.Empty;
        AnswerTitleText = string.Empty;
        AnswerMessageText = string.Empty;
    }

    public IReadOnlyList<ReportReasonOptionViewModel> Reasons { get; }

    public bool CanReport => !_session.IsGuest;

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string TitleText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string OriginText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string EvidenceText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string DescriptionText
    {
        get => Get<string>();
        set => Set(value ?? string.Empty);
    }

    [DependsOn(nameof(DescriptionText))]
    public string CounterText => string.Format(
        CultureInfo.CurrentCulture,
        Strings.ReportCounterFormat,
        DescriptionText.Length,
        ReportPolicy.MaximumDescriptionLength);

    [DependsOn(nameof(DescriptionText))]
    public bool IsDescriptionTooLong => !ReportPolicy.IsValidDescription(DescriptionText);

    public string DescriptionErrorText { get; }

    public string ReasonErrorText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(ReasonErrorText))]
    public bool HasReasonError => ReasonErrorText.Length > 0;

    public bool IsSending
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsSending))]
    public bool CanSend => !IsSending;

    [DependsOn(nameof(IsSending))]
    public string SendKey => IsSending ? nameof(Strings.ReportSending) : nameof(Strings.ReportSend);

    public bool IsAnswerShown
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsAnswerShown))]
    public bool IsFormShown => !IsAnswerShown;

    public string AnswerTitleText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string AnswerMessageText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsAnswerBackToForm
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsAnswerBackToForm))]
    public string AnswerButtonKey =>
        IsAnswerBackToForm ? nameof(Strings.ReportBackToForm) : nameof(Strings.ReportUnderstood);

    public void OpenFromMatch(string nickname, int matchId)
    {
        var evidence = new ReportEvidence(matchId, IsFromRoom: false);
        Open(nickname, evidence, Strings.ReportFromMatch, Strings.ReportEvidenceMatch);
    }

    public void OpenFromRoom(string nickname, string roomCode)
    {
        ArgumentNullException.ThrowIfNull(roomCode);

        string roomText = string.Format(CultureInfo.CurrentCulture, Strings.ReportRoomFormat, roomCode);
        var evidence = new ReportEvidence(MatchId: null, IsFromRoom: true);
        Open(nickname, evidence, roomText, roomText);
    }

    public void OpenFromFriends(string nickname)
    {
        var evidence = new ReportEvidence(MatchId: null, IsFromRoom: false);
        Open(nickname, evidence, Strings.ReportFromFriends, Strings.ReportEvidenceNone);
    }

    public void OpenFromLobbyChat(string nickname)
    {
        var evidence = new ReportEvidence(MatchId: null, IsFromRoom: false);
        Open(nickname, evidence, Strings.ReportFromLobbyChat, Strings.ReportEvidenceNone);
    }

    public void OpenFromProfile(string nickname)
    {
        var evidence = new ReportEvidence(MatchId: null, IsFromRoom: false);
        Open(nickname, evidence, Strings.ReportFromProfile, Strings.ReportEvidenceNone);
    }

    public void SelectReason(ReportedConduct conduct)
    {
        foreach (ReportReasonOptionViewModel reason in Reasons)
        {
            reason.IsSelected = reason.Conduct == conduct;
        }

        ReasonErrorText = string.Empty;
    }

    public void Close()
    {
        if (IsSending)
        {
            return;
        }

        IsOpen = false;
    }

    public void AcknowledgeAnswer()
    {
        if (IsAnswerBackToForm)
        {
            IsAnswerShown = false;
            return;
        }

        IsOpen = false;
    }

    public async Task Send()
    {
        if (!IsOpen || IsSending || IsAnswerShown || !AcceptForm())
        {
            return;
        }

        ReportRequest request = CreateRequest();
        IsSending = true;
        try
        {
            await Task.Run(() => _reports.ReportPlayer(_session.Token, request));
            ShowAnswer(Strings.ReportSentTitle, Strings.ReportSentMessage, isBackToForm: false);
        }
        catch (ReportRejectedException ex)
        {
            _logger.Info($"The server turned down the report. Rejection={ex.Rejection}");
            ShowRejection(ex);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The report could not be saved by the server.", ex);
            ShowAnswer(Strings.ReportFailedTitle, Strings.ReportFailedMessage, isBackToForm: true);
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Warn("The report could not be sent because the server is unreachable.", ex);
            ShowAnswer(Strings.ReportFailedTitle, Strings.ReportFailedMessage, isBackToForm: true);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Warn("The connection was lost while the report was being sent.", ex);
            ShowAnswer(Strings.ReportUnknownTitle, Strings.ReportUnknownMessage, isBackToForm: false);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The report could not be sent because the session is no longer valid.", ex);
            ShowAnswer(Strings.ReportFailedTitle, Strings.ReportSessionEndedMessage, isBackToForm: false);
        }
        finally
        {
            IsSending = false;
        }
    }

    private void Open(string nickname, ReportEvidence evidence, string originText, string evidenceText)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        if (!CanReport || IsSending)
        {
            return;
        }

        _reportedNickname = nickname;
        _evidence = evidence;
        string playerName = PlayerNameText.Show(nickname);
        TitleText = string.Format(CultureInfo.CurrentCulture, Strings.ReportTitleFormat, playerName);
        OriginText = originText;
        EvidenceText = evidenceText;
        DescriptionText = string.Empty;
        ReasonErrorText = string.Empty;
        foreach (ReportReasonOptionViewModel reason in Reasons)
        {
            reason.IsSelected = false;
        }

        IsAnswerShown = false;
        IsOpen = true;
    }

    private bool AcceptForm()
    {
        bool hasReason = Reasons.Any(reason => reason.IsSelected);
        ReasonErrorText = hasReason ? string.Empty : Strings.ReportChooseReason;
        return hasReason && !IsDescriptionTooLong;
    }

    private ReportRequest CreateRequest()
    {
        ReportReasonOptionViewModel selectedReason = Reasons.First(reason => reason.IsSelected);
        return new ReportRequest
        {
            ReportedNickname = _reportedNickname,
            Conduct = selectedReason.Conduct,
            Description = DescriptionText.Trim(),
            MatchId = _evidence.MatchId,
            IsFromRoom = _evidence.IsFromRoom,
        };
    }

    private void ShowRejection(ReportRejectedException rejected)
    {
        switch (rejected.Rejection)
        {
            case ReportRejection.Duplicate:
                string playerName = PlayerNameText.Show(_reportedNickname);
                string duplicateMessage = string.Format(
                    CultureInfo.CurrentCulture,
                    Strings.ReportDuplicateMessageFormat,
                    playerName);
                ShowAnswer(Strings.ReportDuplicateTitle, duplicateMessage, isBackToForm: false);
                return;
            case ReportRejection.Throttled:
                string throttledMessage = string.Format(
                    CultureInfo.CurrentCulture,
                    Strings.ReportThrottledMessageFormat,
                    rejected.RemainingWaitMinutes);
                ShowAnswer(Strings.ReportThrottledTitle, throttledMessage, isBackToForm: false);
                return;
            case ReportRejection.InvalidTarget:
                ShowAnswer(Strings.ReportFailedTitle, Strings.ReportUnavailableMessage, isBackToForm: false);
                return;
            case ReportRejection.GuestAccount:
            case ReportRejection.InvalidReason:
            case ReportRejection.InvalidDescription:
                _logger.Warn($"The client let through a report the server considers invalid. Rejection={rejected.Rejection}");
                ShowAnswer(Strings.ReportFailedTitle, Strings.ReportFailedMessage, isBackToForm: true);
                return;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(rejected),
                    rejected.Rejection,
                    "Unsupported report rejection.");
        }
    }

    private void ShowAnswer(string titleText, string messageText, bool isBackToForm)
    {
        AnswerTitleText = titleText;
        AnswerMessageText = messageText;
        IsAnswerBackToForm = isBackToForm;
        IsAnswerShown = true;
    }
}
