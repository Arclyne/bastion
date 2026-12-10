using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Contracts.Notifications;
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
    private readonly Action<NotificationSubscription, Exception> _reportFailedDelivery;
    private int _drainState = Idle;
    private bool _hasFailed;

    public NotificationSubscription(
        int accountId,
        INotificationCallback callback,
        TaskScheduler deliveryScheduler,
        Action<NotificationSubscription, Exception> reportFailedDelivery)
    {
        ArgumentNullException.ThrowIfNull(callback);
        ArgumentNullException.ThrowIfNull(deliveryScheduler);
        ArgumentNullException.ThrowIfNull(reportFailedDelivery);

        AccountId = accountId;
        Callback = callback;
        _deliveryScheduler = deliveryScheduler;
        _reportFailedDelivery = reportFailedDelivery;
    }

    public int AccountId { get; }

    public INotificationCallback Callback { get; }

    public void Enqueue(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        if (Volatile.Read(ref _hasFailed))
        {
            return;
        }

        _pendingNotifications.Enqueue(notification);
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
        while (_pendingNotifications.TryDequeue(out Notification? notification))
        {
            if (!TryDeliver(notification))
            {
                return;
            }
        }

        Volatile.Write(ref _drainState, Idle);
        if (!_pendingNotifications.IsEmpty)
        {
            StartDrainIfIdle();
        }
    }

    private bool TryDeliver(Notification notification)
    {
        try
        {
            Callback.ReceiveNotification(notification);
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
