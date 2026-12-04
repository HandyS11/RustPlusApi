using System;
using Microsoft.Extensions.Logging;
using RustPlusContracts;
using Xunit;

namespace RustPlusApi.UnitTests;

public class RustPlusLoggingTests
{
    private static DirectConnection AnyConnection() => new("127.0.0.1", 1, 1UL, 1);

    [Fact]
    public void Constructor_WithNoOptions_DoesNotThrow()
    {
        using var client = new RustPlus(AnyConnection());
        Assert.False(client.IsConnected);
    }

    [Fact]
    public void Constructor_WithOptionsButNoFactory_DoesNotThrow()
    {
        using var client = new RustPlus(AnyConnection(), new RustPlusSocketOptions());
        Assert.False(client.IsConnected);
    }

    [Fact]
    public void Constructor_WithLoggerFactory_DoesNotThrow()
    {
        var factory = new SpyLoggerFactory();
        using var client = new RustPlus(AnyConnection(), loggerFactory: factory);
        Assert.False(client.IsConnected);
    }

    [Fact]
    public void UnknownBroadcast_LogsWarning()
    {
        var factory = new SpyLoggerFactory();
        using var client = new TestableRustPlus(factory);

        client.InvokeParseNotification(new AppBroadcast());

        Assert.Single(factory.Logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message.Contains("Unknown broadcast", StringComparison.Ordinal));
    }

    [Fact]
    public void CameraTreesBroadcast_IsConsumed_NotLoggedAsUnknown()
    {
        // Every camera viewer receives tree cells since server build 27096015; they feed the
        // known-tree-cell bookkeeping and must not raise an "unknown broadcast" warning each time.
        var factory = new SpyLoggerFactory();
        using var client = new TestableRustPlus(factory);

        client.InvokeParseNotification(new AppBroadcast
        {
            CameraTrees = new AppTreeCells()
        });

        Assert.DoesNotContain(factory.Logger.Entries, e => e.Level == LogLevel.Warning);
    }

    /// <summary>Exposes the protected ParseNotification so the unknown-broadcast path can be driven.</summary>
    /// <param name="loggerFactory">The logger factory under test.</param>
    private sealed class TestableRustPlus(ILoggerFactory loggerFactory)
        : RustPlus(new DirectConnection("127.0.0.1", 1, 1UL, 1), loggerFactory: loggerFactory)
    {
        public void InvokeParseNotification(AppBroadcast broadcast) => ParseNotification(broadcast);
    }
}
