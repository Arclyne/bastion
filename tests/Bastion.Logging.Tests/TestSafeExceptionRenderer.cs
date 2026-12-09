using System;
using System.IO;
using System.Threading.Tasks;
using log4net.ObjectRenderer;
using Xunit;

namespace Bastion.Logging.Tests;

public sealed class TestSafeExceptionRenderer
{
    private const string SensitiveMessage = "Could not reach net.tcp://10.0.0.5:8000 at C:\\Users\\player\\game.cs in dbo.Account of Bastion.Server";
    private const string TimeoutDetail = "Detail=Timeout";

    [Theory]
    [InlineData("net.tcp")]
    [InlineData("10.0.0.5")]
    [InlineData("C:\\Users")]
    [InlineData("dbo.")]
    [InlineData("Bastion.")]
    [InlineData(" at ")]
    public void RenderObject_NestedFailureWithSensitiveMessages_WritesNoFragment(string fragment)
    {
        var failure = new InvalidOperationException(SensitiveMessage, new TimeoutException(SensitiveMessage));

        string text = Render(failure, DescribeNoDetail);

        Assert.DoesNotContain(fragment, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RenderObject_FailureThrownAfterAwait_WritesClassAndMethodStepsFromCatchToThrow()
    {
        Exception failure = await CatchFailureAsync();

        string text = Render(failure, DescribeNoDetail);

        Assert.EndsWith("Origin=TestSafeExceptionRenderer/CatchFailureAsync > TestSafeExceptionRenderer/ThrowAfterAwaitAsync", text, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderObject_ExceptionNeverThrown_WritesOnlyTheFailure()
    {
        var failure = new InvalidOperationException(SensitiveMessage);

        string text = Render(failure, DescribeNoDetail);

        Assert.Equal("    Failure=InvalidOperation", text);
    }

    [Fact]
    public void RenderObject_RootCauseWithDetail_WritesTheDetail()
    {
        var failure = new InvalidOperationException(SensitiveMessage, new TimeoutException(SensitiveMessage));

        string text = Render(failure, DescribeTimeout);

        Assert.Equal("    Failure=InvalidOperation; Cause=Timeout; " + TimeoutDetail, text);
    }

    [Fact]
    public void RenderObject_DetailAboveRootCause_WritesTheDetail()
    {
        var failure = new InvalidOperationException(
            SensitiveMessage,
            new TimeoutException(SensitiveMessage, new IOException(SensitiveMessage)));

        string text = Render(failure, DescribeTimeout);

        Assert.Equal("    Failure=InvalidOperation; Cause=IO; " + TimeoutDetail, text);
    }

    [Fact]
    public void RenderObject_DetailOnEveryFailure_WritesTheOutermostDetail()
    {
        var failure = new InvalidOperationException(SensitiveMessage, new TimeoutException(SensitiveMessage));

        string text = Render(failure, DescribeFailureType);

        Assert.Equal("    Failure=InvalidOperation; Cause=Timeout; Detail=InvalidOperationException", text);
    }

    private static string Render(Exception failure, Func<Exception, string> detailFormatter)
    {
        var renderer = new SafeExceptionRenderer(detailFormatter);
        using var writer = new StringWriter();
        renderer.RenderObject(new RendererMap(), failure, writer);
        return writer.ToString();
    }

    private static string DescribeNoDetail(Exception failure)
    {
        return string.Empty;
    }

    private static string DescribeTimeout(Exception failure)
    {
        if (failure is not TimeoutException)
        {
            return string.Empty;
        }

        return TimeoutDetail;
    }

    private static string DescribeFailureType(Exception failure)
    {
        string typeName = failure.GetType().Name;
        string detail = $"Detail={typeName}";
        return detail;
    }

    private static async Task<Exception> CatchFailureAsync()
    {
        try
        {
            await ThrowAfterAwaitAsync();
        }
        catch (TimeoutException ex)
        {
            return ex;
        }

        return new InvalidOperationException();
    }

    private static async Task ThrowAfterAwaitAsync()
    {
        await Task.Yield();
        throw new TimeoutException(SensitiveMessage);
    }
}
