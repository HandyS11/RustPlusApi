using RustPlusApi.Data;
using RustPlusContracts;
using Xunit;

namespace RustPlusApi.UnitTests;

/// <summary>
/// The <see cref="RustPlusSocket"/> members that no test reaches through <see cref="RustPlus"/>,
/// because <see cref="RustPlus"/> itself is what hides them: the finalizer arm of the dispose
/// pattern, and the default <c>ParseNotification</c> and <c>OnConnecting</c> extension points that
/// every shipped derived class overrides. They need a derived type that does none of that, which is
/// what <see cref="BareSocket"/> is.
/// </summary>
public sealed class RustPlusSocketBaseTests
{
    private static DirectConnection AnyConnection() => new("localhost", 28082, 76561198000000000, 123456789);

    [Fact]
    public void Dispose_WithDisposingFalse_ReleasesNothingManaged()
    {
        using var socket = new BareSocket(AnyConnection());

        // The finalizer arm: it must return before touching any managed field, and must leave the
        // instance usable so the real Dispose() below still does the managed teardown exactly once.
        socket.InvokeDispose(disposing: false);

        Assert.False(socket.IsConnected);
    }

    [Fact]
    public void ParseNotification_DefaultImplementation_IgnoresTheBroadcast()
    {
        using var socket = new BareSocket(AnyConnection());

        // The base extension point is a deliberate no-op: a derived class that does not override it
        // must not fault the receive loop when a broadcast arrives, including a null one.
        socket.InvokeParseNotification(new AppBroadcast());
        socket.InvokeParseNotification(null);

        Assert.False(socket.IsConnected);
    }

    [Fact]
    public void OnConnecting_DefaultImplementation_DoesNothing()
    {
        using var socket = new BareSocket(AnyConnection());

        // The base hook is a deliberate no-op: a derived class with no per-connection state to reset
        // must be able to connect without overriding it.
        socket.InvokeOnConnecting();

        Assert.False(socket.IsConnected);
    }

    /// <summary>A <see cref="RustPlusSocket"/> that overrides nothing, exposing the protected
    /// members under test. It never connects — every path is offline by construction.</summary>
    /// <param name="connection">Endpoint and credentials; never dialled.</param>
    private sealed class BareSocket(RustPlusConnection connection) : RustPlusSocket(connection)
    {
        internal void InvokeDispose(bool disposing) => Dispose(disposing);

        internal void InvokeParseNotification(AppBroadcast? broadcast) => ParseNotification(broadcast);

        internal void InvokeOnConnecting() => OnConnecting();
    }
}
