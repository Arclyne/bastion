using System;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

public sealed class PrivateRoomBench : IDisposable
{
    private const string SessionToken = "session-token";
    private const string PreferredLanguage = "es-MX";
    private const int MaximumWaitSteps = 200;
    private const int WaitStepMilliseconds = 10;

    private static readonly DateTimeOffset _now = new(2027, 1, 1, 18, 0, 0, TimeSpan.Zero);

    private PrivateRoomViewModel? _viewModel;

    public FakeRoomClient Rooms { get; } = new();

    public FakeRoomInvitationClient Invitations { get; } = new();

    public ManualTimeProvider Time { get; } = new(_now);

    public PrivateRoomViewModel CreateHost()
    {
        return CreateViewModel(PrivateRoomSampleFactory.HostNickname);
    }

    public PrivateRoomViewModel CreateGuest()
    {
        return CreateViewModel(PrivateRoomSampleFactory.GuestNickname);
    }

    public async Task<PrivateRoomViewModel> OpenRoomAsHost(PrivateRoom room)
    {
        PrivateRoomViewModel host = CreateHost();
        Rooms.NextRoom = room;
        host.OpenCreateSheet();
        await host.ConfirmSheet();
        return host;
    }

    public async Task<PrivateRoomViewModel> JoinRoomAsGuest(PrivateRoom room)
    {
        PrivateRoomViewModel guest = CreateGuest();
        Rooms.NextRoom = room;
        TypeCode(guest);
        await guest.JoinWithCode();
        return guest;
    }

    public static void TypeCode(PrivateRoomViewModel guest)
    {
        ArgumentNullException.ThrowIfNull(guest);

        guest.OpenJoinDialog();
        guest.JoinDialog.CodeText = PrivateRoomSampleFactory.Code;
    }

    public async Task FinishThroughRetries(Task step)
    {
        ArgumentNullException.ThrowIfNull(step);

        while (!step.IsCompleted)
        {
            await WaitUntilRetrying(step);
            Time.Advance(PrivateRoomViewModel.RetryDelay);
        }

        await step;
    }

    public Task WaitUntilRetrying(Task step)
    {
        ArgumentNullException.ThrowIfNull(step);

        return WaitUntil(() => step.IsCompleted || IsRetryScheduled());
    }

    public static async Task WaitUntil(Func<bool> isDone)
    {
        ArgumentNullException.ThrowIfNull(isDone);

        for (int wait = 0; wait < MaximumWaitSteps && !isDone(); wait++)
        {
            await Task.Delay(WaitStepMilliseconds, TestContext.Current.CancellationToken);
        }
    }

    public void Dispose()
    {
        _viewModel?.Dispose();
    }

    private bool IsRetryScheduled()
    {
        return Time.ListActiveSchedules().Any(schedule => schedule.DueTime == PrivateRoomViewModel.RetryDelay);
    }

    private PrivateRoomViewModel CreateViewModel(string nickname)
    {
        var session = new LoggedInSession(SessionToken, nickname, PreferredLanguage);
        Func<PrivateRoomViewModel> createViewModel = () => new PrivateRoomViewModel(
            session,
            Rooms,
            Invitations,
            Substitute.For<IClipboard>(),
            new ProfilePhotoCache(session, new FakeProfileClient()),
            Time);
        _viewModel = InlineUiContext.CreateViewModel(createViewModel);
        return _viewModel;
    }
}
