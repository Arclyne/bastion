using System;
using System.Threading;
using log4net;

namespace Bastion.Server.Application.Common;

public sealed class ConcurrentChangeRetry : IConcurrentChangeRetry
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(ConcurrentChangeRetry));
    private static readonly TimeSpan _retryWait = TimeSpan.FromMilliseconds(100);

    private readonly IUnitOfWork _unitOfWork;

    public ConcurrentChangeRetry(IUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);

        _unitOfWork = unitOfWork;
    }

    public TResult Run<TResult>(Func<TResult> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        try
        {
            return operation();
        }
        catch (ConcurrentChangeException ex)
        {
            _logger.Warn("Another request changed the same rows first. The operation runs once more.", ex);
        }

        _unitOfWork.DiscardChanges();
        Thread.Sleep(_retryWait);
        return operation();
    }
}
