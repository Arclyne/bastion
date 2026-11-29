using System;
using Bastion.Client.Networking.Channels;
using log4net;

namespace Bastion.Client.Screens;

public static class OneWayCall
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(OneWayCall));

    public static void RunQuietly(Action call, string operationName)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(operationName);

        try
        {
            call();
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Warn($"A one-way request could not reach the server. Operation={operationName}", ex);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Warn($"A one-way request lost the connection. Operation={operationName}", ex);
        }
        catch (ServerErrorException ex)
        {
            _logger.Warn($"A one-way request failed on the server. Operation={operationName}", ex);
        }
    }
}
