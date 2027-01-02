using System;

namespace Bastion.Server.Application.Common;

public interface IConcurrentChangeRetry
{
    TResult Run<TResult>(Func<TResult> operation);
}
