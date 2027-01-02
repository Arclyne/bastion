using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Contracts.Notifications;
using Bastion.Server.Application.Sessions;
using CoreWCF;
using log4net;

namespace Bastion.Server.Host.Sessions;

public sealed class NotificationSubscription
{
    private const int Idle = 0;
    private const int Draining = 1;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(NotificationSubscription));

    private readonly ConcurrentQueue<Notification> _pendingNotifications = new();
    private readonly TaskScheduler _deliveryScheduler;
    private readonly Action<NotificationSubscription> _closeChannel;
    private readonly Action<NotificationSubscription, Exception> _reportFailedDelivery;
    private int _drainState = Idle;
    private bool _hasFailed;
    private bool _isClosing;

    public NotificationSubscription(
        PlayerSession session,
        INotificationCallback callback,
        TaskScheduler deliveryScheduler,
        Action<NotificationSubscription> closeChannel,
        Action<NotificationSubscription, Exception> reportFailedDelivery)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(callback);
        ArgumentNullException.ThrowIfNull(deliveryScheduler);
        ArgumentNullException.ThrowIfNull(closeChannel);
        ArgumentNullException.ThrowIfNull(reportFailedDelivery);

        Session = session;
        Callback = callback;
        _deliveryScheduler = deliveryScheduler;
        _closeChannel = closeChannel;
        _reportFailedDelivery = reportFailedDelivery;
    }

    public PlayerSession Session { get; }

    public int AccountId => Session.AccountId;

    public INotificationCallback Callback { get; }

    public bool IsClosing => Volatile.Read(ref _isClosing);

    public void Enqueue(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        if (Volatile.Read(ref _hasFailed) || IsClosing)
        {
            return;
        }

        _pendingNotifications.Enqueue(notification);
        StartDrainIfIdle();
    }

    public void CloseAfterPending()
    {
        Volatile.Write(ref _isClosing, true);
        StartDrainIfIdle();
    }

    private void StartDrainIfIdle()
    {
        if (Interlocked.CompareExchange(ref _drainState, Draining, Idle) != Idle)
        {
            return;
        }

        Task drain = Task.Factory.StartNew(
            Drain,
            CancellationToken.None,
            TaskCreationOptions.DenyChildAttach,
            _deliveryScheduler);
        drain.ContinueWith(
            ReportStoppedDrain,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            _deliveryScheduler);
    }

    private void ReportStoppedDrain(Task drain)
    {
        Exception cause = drain.Exception?.GetBaseException()
            ?? throw new InvalidOperationException("A faulted delivery has no exception.");
        _logger.Error($"The notifications of a player stopped unexpectedly. AccountId={AccountId}", cause);
        if (!Volatile.Read(ref _hasFailed))
        {
            Fail(cause);
        }
    }

    private void Drain()
    {
        bool wasClosing = IsClosing;
        if (!TryDeliverPending())
        {
            return;
        }

        if (wasClosing)
        {
            _closeChannel(this);
            return;
        }

        Volatile.Write(ref _drainState, Idle);
        if (!_pendingNotifications.IsEmpty || IsClosing)
        {
            StartDrainIfIdle();
        }
    }

    private bool TryDeliverPending()
    {
        while (_pendingNotifications.TryDequeue(out Notification? notification))
        {
            if (!TryDeliver(notification))
            {
                return false;
            }
        }

        return true;
    }

    private bool TryDeliver(Notification notification)
    {
        try
        {
            Callback.Notify(notification);
            return true;
        }
        catch (CommunicationException ex)
        {
            Fail(ex);
        }
        catch (TimeoutException ex)
        {
            Fail(ex);
        }
        catch (ObjectDisposedException ex)
        {
            Fail(ex);
        }

        return false;
    }

    private void Fail(Exception cause)
    {
        Volatile.Write(ref _hasFailed, true);
        _pendingNotifications.Clear();
        _reportFailedDelivery(this, cause);
    }
}
