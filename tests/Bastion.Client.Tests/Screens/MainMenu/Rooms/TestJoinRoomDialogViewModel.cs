using System;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

public sealed class TestJoinRoomDialogViewModel : IDisposable
{
    private const string LowercaseCode = "k7mtq3";
    private const string CodeWithDash = "K7M-TQ3";
    private const string CodeWithAccent = "K7\u00C9MTQ3";
    private const string LongCode = "K7MTQ3XY";
    private const string CodeWithConfusingLetter = "K7MTQO";
    private const string ShortCode = "K7M";
    private const string LetterCode = "KMTQRW";
    private const string TextWithLetterCode = "Sala: KMTQRW. Puedes entrar ya";

    private static readonly DateTimeOffset _now = new(2026, 11, 19, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan _oneSecond = TimeSpan.FromSeconds(1);

    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly JoinRoomDialogViewModel _dialog;

    public TestJoinRoomDialogViewModel()
    {
        Func<JoinRoomDialogViewModel> createDialog = () => new JoinRoomDialogViewModel(_timeProvider);
        _dialog = InlineUiContext.CreateViewModel(createDialog);
    }

    public void Dispose()
    {
        _dialog.Dispose();
    }

    [Fact]
    public void CodeText_Lowercase_TurnsUppercase()
    {
        _dialog.CodeText = LowercaseCode;

        Assert.Equal(PrivateRoomSampleFactory.Code, _dialog.CodeText);
    }

    [Fact]
    public void CodeText_WithDash_DropsTheDash()
    {
        _dialog.CodeText = CodeWithDash;

        Assert.Equal(PrivateRoomSampleFactory.Code, _dialog.CodeText);
    }

    [Fact]
    public void CodeText_TooLong_KeepsSixCharacters()
    {
        _dialog.CodeText = LongCode;

        Assert.Equal(PrivateRoomSampleFactory.Code, _dialog.CodeText);
    }

    [Theory]
    [InlineData("Sala: k7mtq3")]
    [InlineData("Sala:k7mtq3")]
    [InlineData("k7mtq3 es la sala")]
    [InlineData("Entra a la sala K7MTQ3 cuando puedas")]
    [InlineData("Entra con k7mtq3 cuando puedas")]
    [InlineData("codigo-K7MTQ3")]
    [InlineData("Sala: K7M-TQ3")]
    public void CodeText_PastedWithOtherWords_FindsTheCode(string pastedText)
    {
        _dialog.CodeText = pastedText;

        Assert.Equal(PrivateRoomSampleFactory.Code, _dialog.CodeText);
    }

    [Fact]
    public void CodeText_CodeWithoutDigitsBeforeAnotherWord_FindsTheCode()
    {
        _dialog.CodeText = TextWithLetterCode;

        Assert.Equal(LetterCode, _dialog.CodeText);
    }

    [Fact]
    public void CodeText_LetterWithAccent_DropsTheLetter()
    {
        _dialog.CodeText = CodeWithAccent;

        Assert.Equal(PrivateRoomSampleFactory.Code, _dialog.CodeText);
    }

    [Fact]
    public void CodeText_AnotherCode_ClearsTheError()
    {
        _dialog.CodeText = PrivateRoomSampleFactory.Code;
        _dialog.ShowRejection(RoomRejection.RoomNotFound, TimeSpan.Zero);

        _dialog.CodeText = ShortCode;

        Assert.False(_dialog.HasError);
    }

    [Fact]
    public void CodeText_SameCode_KeepsTheError()
    {
        _dialog.CodeText = PrivateRoomSampleFactory.Code;
        _dialog.ShowRejection(RoomRejection.RoomNotFound, TimeSpan.Zero);

        _dialog.CodeText = PrivateRoomSampleFactory.Code;

        Assert.True(_dialog.HasError);
    }

    [Fact]
    public void CodeText_AnotherCodeDuringTheWait_KeepsTheMessage()
    {
        _dialog.ShowRejection(RoomRejection.TooManyAttempts, _retryDelay);

        _dialog.CodeText = ShortCode;

        Assert.Equal(Strings.RoomJoinTooMany, _dialog.ErrorText);
    }

    [Fact]
    public void CanEnter_ShortCode_IsFalse()
    {
        _dialog.CodeText = ShortCode;

        bool canEnter = _dialog.CanEnter;

        Assert.False(canEnter);
    }

    [Fact]
    public void AcceptCode_ConfusingLetter_SaysTheFormat()
    {
        _dialog.CodeText = CodeWithConfusingLetter;

        _dialog.AcceptCode();

        Assert.Equal(Strings.RoomJoinInvalid, _dialog.ErrorText);
    }

    [Fact]
    public void ShowRejection_TooManyAttempts_TurnsOffEnter()
    {
        _dialog.CodeText = PrivateRoomSampleFactory.Code;

        _dialog.ShowRejection(RoomRejection.TooManyAttempts, _retryDelay);

        Assert.False(_dialog.CanEnter);
    }

    [Fact]
    public void ShowRejection_TooManyAttempts_SaysToWaitALittle()
    {
        _dialog.ShowRejection(RoomRejection.TooManyAttempts, _retryDelay);

        Assert.Equal(Strings.RoomJoinTooMany, _dialog.ErrorText);
    }

    [Fact]
    public void ShowRejection_TooManyAttemptsBeforeTheWaitPassed_KeepsEnterOff()
    {
        _dialog.CodeText = PrivateRoomSampleFactory.Code;
        _dialog.ShowRejection(RoomRejection.TooManyAttempts, _retryDelay);

        _timeProvider.Advance(_retryDelay - _oneSecond);

        Assert.Equal((false, Strings.RoomJoinTooMany), (_dialog.CanEnter, _dialog.ErrorText));
    }

    [Fact]
    public void ShowRejection_TooManyAttemptsAndTheWaitPassed_ClearsTheMessage()
    {
        _dialog.ShowRejection(RoomRejection.TooManyAttempts, _retryDelay);

        _timeProvider.Advance(_retryDelay);

        Assert.Equal(string.Empty, _dialog.ErrorText);
    }

    [Fact]
    public void ShowRejection_TooManyAttemptsWithNoWaitLeft_TurnsEnterBackOnAtOnce()
    {
        _dialog.CodeText = PrivateRoomSampleFactory.Code;

        _dialog.ShowRejection(RoomRejection.TooManyAttempts, TimeSpan.Zero);

        Assert.True(_dialog.CanEnter);
    }

    [Fact]
    public void ShowRejection_TooManyAttemptsAndTheWaitPassed_TurnsEnterBackOn()
    {
        _dialog.CodeText = PrivateRoomSampleFactory.Code;
        _dialog.ShowRejection(RoomRejection.TooManyAttempts, _retryDelay);

        _timeProvider.Advance(_retryDelay);

        Assert.True(_dialog.CanEnter);
    }

    [Fact]
    public void ShowRejection_TooManyAttemptsAndTheWaitPassed_StopsTheTimer()
    {
        _dialog.ShowRejection(RoomRejection.TooManyAttempts, _retryDelay);

        _timeProvider.Advance(_retryDelay);

        Assert.Equal(0, _timeProvider.CountActiveTimers());
    }

    [Fact]
    public void Open_DuringTheWait_KeepsTheMessage()
    {
        _dialog.ShowRejection(RoomRejection.TooManyAttempts, _retryDelay);

        _dialog.Open();

        Assert.Equal(Strings.RoomJoinTooMany, _dialog.ErrorText);
    }

    [Fact]
    public void Open_AfterAnotherRejection_ClearsTheMessage()
    {
        _dialog.ShowRejection(RoomRejection.RoomNotFound, TimeSpan.Zero);

        _dialog.Open();

        Assert.False(_dialog.HasError);
    }

    [Theory]
    [InlineData(true, nameof(Strings.RoomJoinEntering))]
    [InlineData(false, nameof(Strings.RoomJoinEnter))]
    public void EnterKey_WhileSendingOrNot_SaysWhatIsHappening(bool isSending, string expectedKey)
    {
        _dialog.IsSending = isSending;

        Assert.Equal(expectedKey, _dialog.EnterKey);
    }

    [Theory]
    [InlineData(RoomRejection.RoomNotFound)]
    [InlineData(RoomRejection.RoomFull)]
    [InlineData(RoomRejection.Kicked)]
    [InlineData(RoomRejection.MatchStarted)]
    public void ShowRejection_RoomNotOpenToThePlayer_SaysTheRoomIsUnavailable(RoomRejection rejection)
    {
        _dialog.ShowRejection(rejection, TimeSpan.Zero);

        Assert.Equal(Strings.RoomJoinUnavailable, _dialog.ErrorText);
    }

    [Fact]
    public void ShowRejection_GuestAccount_SaysOnlyRegisteredAccountsCanJoin()
    {
        _dialog.ShowRejection(RoomRejection.GuestAccount, TimeSpan.Zero);

        Assert.Equal(Strings.RegisteredAccountsOnly, _dialog.ErrorText);
    }
}
