using System.Collections.Concurrent;
using RustPlusApi.Data.Cameras;
using RustPlusApi.Data.Events;
using RustPlusApi.MockServer;
using RustPlusContracts;
using Xunit;

namespace RustPlusApi.IntegrationTests;

/// <summary>
/// End-to-end tests for the camera protocol layer against the mock server:
/// subscribe/input/unsubscribe plus the <c>OnCameraRaysReceived</c> stream.
/// </summary>
public class CameraClientTests
{
    private const ulong PlayerId = 76561198000000000;
    private const int PlayerToken = 123456789;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task SubscribeToCameraAsync_ReturnsMappedCameraInfo()
    {
        await using var server = new MockRustPlusServer();
        server.Start();
        await using var client =
            new RustPlus(new DirectConnection(MockRustPlusServer.Host, server.Port, PlayerId, PlayerToken));
        await client.ConnectAsync().WaitAsync(Timeout);

        var response = await client.SubscribeToCameraAsync("CAM01").WaitAsync(Timeout);

        Assert.True(response.IsSuccess);
        Assert.Equal(640, response.Data!.Width);
        Assert.True(response.Data.ControlFlags.HasFlag(CameraControlFlags.Movement));
    }

    [Fact]
    public async Task SendCameraInputAsync_AndUnsubscribe_ReportSuccess()
    {
        await using var server = new MockRustPlusServer();
        server.Start();
        await using var client =
            new RustPlus(new DirectConnection(MockRustPlusServer.Host, server.Port, PlayerId, PlayerToken));
        await client.ConnectAsync().WaitAsync(Timeout);

        var input = await client.SendCameraInputAsync(CameraButtons.Forward | CameraButtons.FirePrimary)
            .WaitAsync(Timeout);
        var unsubscribe = await client.UnsubscribeFromCameraAsync().WaitAsync(Timeout);

        Assert.True(input.IsSuccess);
        Assert.True(unsubscribe.IsSuccess);
    }

    [Fact]
    public async Task CameraRaysBroadcast_RaisesOnCameraRaysReceived()
    {
        await using var server = new MockRustPlusServer();
        server.Start();
        await using var client =
            new RustPlus(new DirectConnection(MockRustPlusServer.Host, server.Port, PlayerId, PlayerToken));

        var received = new TaskCompletionSource<CameraRaysEventArg>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        client.OnCameraRaysReceived += (_, e) => received.TrySetResult(e);

        await client.ConnectAsync().WaitAsync(Timeout);
        await client.SubscribeToCameraAsync("CAM01").WaitAsync(Timeout);
        await server.BroadcastAsync(MockResponses.CameraRaysBroadcast());

        var frame = await received.Task.WaitAsync(Timeout);

        Assert.Equal(65f, frame.VerticalFov);
        Assert.Single(frame.Entities);
        Assert.NotEmpty(frame.RayData);
    }

    [Fact]
    public async Task SubscribeToCameraAsync_RequestsViewVersion1()
    {
        // Since server build 27096015 a subscribe below version 1 is refused with "update_app".
        var subscribes = new ConcurrentQueue<AppCameraSubscribe>();
        await using var server = new MockRustPlusServer(CaptureSubscribes(subscribes));
        server.Start();
        await using var client =
            new RustPlus(new DirectConnection(MockRustPlusServer.Host, server.Port, PlayerId, PlayerToken));
        await client.ConnectAsync().WaitAsync(Timeout);

        var response = await client.SubscribeToCameraAsync("CAM01").WaitAsync(Timeout);

        Assert.True(response.IsSuccess);
        var subscribe = Assert.Single(subscribes);
        Assert.Equal("CAM01", subscribe.CameraId);
        Assert.Equal(1u, subscribe.Version);
        // protobuf-net reads an absent repeated field back as null: no known cells.
        Assert.Null(subscribe.KnownTreeCells);
    }

    [Fact]
    public async Task SubscribeToCameraAsync_AfterTreeCells_SendsThemAsKnown()
    {
        var subscribes = new ConcurrentQueue<AppCameraSubscribe>();
        await using var server = new MockRustPlusServer(CaptureSubscribes(subscribes));
        server.Start();
        await using var client =
            new RustPlus(new DirectConnection(MockRustPlusServer.Host, server.Port, PlayerId, PlayerToken));
        await client.ConnectAsync().WaitAsync(Timeout);
        await client.SubscribeToCameraAsync("CAM01").WaitAsync(Timeout);

        await server.BroadcastAsync(MockResponses.CameraTreesBroadcast((5, 7), (9, 3)));
        await server.BroadcastAsync(MockResponses.CameraTreesBroadcast((5, 8)));
        await WaitForBroadcastsProcessedAsync(server, client);
        await client.SubscribeToCameraAsync("CAM01").WaitAsync(Timeout);

        // Cell 5 was re-sent at version 8, so only its latest version counts as known.
        Assert.Equal(
            [(5UL << 32) | 8, (9UL << 32) | 3],
            subscribes.ToArray()[^1].KnownTreeCells.Order());
    }

    [Fact]
    public async Task SubscribeToCameraAsync_AfterReconnect_SendsNoKnownTreeCells()
    {
        // A server restart renumbers its cell versions, so cells known on a previous connection
        // must not be reported on the next one.
        var subscribes = new ConcurrentQueue<AppCameraSubscribe>();
        await using var server = new MockRustPlusServer(CaptureSubscribes(subscribes));
        server.Start();
        await using var client =
            new RustPlus(new DirectConnection(MockRustPlusServer.Host, server.Port, PlayerId, PlayerToken));
        await client.ConnectAsync().WaitAsync(Timeout);
        await server.BroadcastAsync(MockResponses.CameraTreesBroadcast((5, 7)));
        await WaitForBroadcastsProcessedAsync(server, client);

        await client.DisconnectAsync().WaitAsync(Timeout);
        await client.ConnectAsync().WaitAsync(Timeout);
        await client.SubscribeToCameraAsync("CAM01").WaitAsync(Timeout);

        Assert.Null(Assert.Single(subscribes).KnownTreeCells);
    }

    private static Func<AppRequest, AppMessage?> CaptureSubscribes(ConcurrentQueue<AppCameraSubscribe> subscribes) =>
        request =>
        {
            if (request.CameraSubscribe is not null)
            {
                subscribes.Enqueue(request.CameraSubscribe);
            }

            return MockResponses.Default(request);
        };

    /// <summary>
    /// Broadcasts carry no sequence number, so nothing acknowledges them. The client handles messages
    /// in arrival order, so once a trailing camera-rays broadcast is raised, every broadcast sent
    /// before it has been processed.
    /// </summary>
    /// <param name="server">The mock server to broadcast from.</param>
    /// <param name="client">The client that must have processed the earlier broadcasts.</param>
    private static async Task WaitForBroadcastsProcessedAsync(MockRustPlusServer server, RustPlus client)
    {
        var received = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnRays(object? _, CameraRaysEventArg __) => received.TrySetResult(true);
        client.OnCameraRaysReceived += OnRays;
        try
        {
            await server.BroadcastAsync(MockResponses.CameraRaysBroadcast());
            await received.Task.WaitAsync(Timeout);
        }
        finally
        {
            client.OnCameraRaysReceived -= OnRays;
        }
    }
}
