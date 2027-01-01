using System.Collections.Concurrent;
using ProtoBuf;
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
    }

    [Fact]
    public async Task SubscribeToCameraAsync_DefaultOverload_KeepsTheRayStream()
    {
        var subscribes = new ConcurrentQueue<AppCameraSubscribe>();
        await using var server = new MockRustPlusServer(CaptureSubscribes(subscribes));
        server.Start();
        await using var client =
            new RustPlus(new DirectConnection(MockRustPlusServer.Host, server.Port, PlayerId, PlayerToken));
        await client.ConnectAsync().WaitAsync(Timeout);

        await client.SubscribeToCameraAsync("CAM01").WaitAsync(Timeout);

        Assert.False(Assert.Single(subscribes).SkipRays);
    }

    [Theory]
    [InlineData(CameraViewVersion.Rays, false)]
    [InlineData(CameraViewVersion.Entities, false)]
    [InlineData(CameraViewVersion.Entities, true)]
    public async Task SubscribeToCameraAsync_WithOptions_RequestsTheViewVersionAndRayChoice(
        CameraViewVersion version,
        bool skipRays)
    {
        var subscribes = new ConcurrentQueue<AppCameraSubscribe>();
        await using var server = new MockRustPlusServer(CaptureSubscribes(subscribes));
        server.Start();
        await using var client =
            new RustPlus(new DirectConnection(MockRustPlusServer.Host, server.Port, PlayerId, PlayerToken));
        await client.ConnectAsync().WaitAsync(Timeout);

        var response = await client.SubscribeToCameraAsync("CAM01", new CameraSubscribeOptions
        {
            ViewVersion = version, SkipRays = skipRays
        }).WaitAsync(Timeout);

        Assert.True(response.IsSuccess);
        var subscribe = Assert.Single(subscribes);
        Assert.Equal("CAM01", subscribe.CameraId);
        Assert.Equal((uint)version, subscribe.Version);
        Assert.Equal(skipRays, subscribe.SkipRays);
    }

    [Fact]
    public async Task SubscribeToCameraAsync_EntitiesRequested_ReportsTheGrantedVersion()
    {
        // A server without Rust premium for the account grants version 1 even when 2 was asked for.
        await using var server = new MockRustPlusServer(request =>
        {
            var reply = MockResponses.Default(request);
            if (request.CameraSubscribe is not null)
            {
                reply.Response.CameraSubscribeInfo.Version = 1;
            }

            return reply;
        });
        server.Start();
        await using var client =
            new RustPlus(new DirectConnection(MockRustPlusServer.Host, server.Port, PlayerId, PlayerToken));
        await client.ConnectAsync().WaitAsync(Timeout);

        var response = await client.SubscribeToCameraAsync("CAM01", new CameraSubscribeOptions
        {
            ViewVersion = CameraViewVersion.Entities
        }).WaitAsync(Timeout);

        Assert.Equal(1u, response.Data!.Version);
    }

    [Fact]
    public async Task SubscribeToCameraAsync_NullOptions_Throws()
    {
        await using var client =
            new RustPlus(new DirectConnection(MockRustPlusServer.Host, 1, PlayerId, PlayerToken));

        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            client.SubscribeToCameraAsync("CAM01", null!));
        Assert.Equal("options", ex.ParamName);
    }

    [Fact]
    public async Task CameraViewBroadcast_RaisesOnCameraViewReceived()
    {
        await using var server = new MockRustPlusServer();
        server.Start();
        await using var client =
            new RustPlus(new DirectConnection(MockRustPlusServer.Host, server.Port, PlayerId, PlayerToken));

        var received = new TaskCompletionSource<CameraViewEventArg>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        client.OnCameraViewReceived += (_, e) => received.TrySetResult(e);

        await client.ConnectAsync().WaitAsync(Timeout);
        await client.SubscribeToCameraAsync("CAM01", new CameraSubscribeOptions
        {
            ViewVersion = CameraViewVersion.Entities
        }).WaitAsync(Timeout);
        await server.BroadcastAsync(MockResponses.CameraViewBroadcast());

        var view = await received.Task.WaitAsync(Timeout);

        Assert.True(view.IsFullSnapshot);
        Assert.Equal(13.5f, view.Hour);
        Assert.Equal("Survivor", view.Entities[0].Name);
        Assert.Equal(CameraViewPlayerPose.Ducked, view.Entities[0].Player!.Pose);
        Assert.Equal(2, view.Entities[1].Grade);
        Assert.Equal([77UL], view.RemovedEntityIds);
    }

    [Fact]
    public async Task SubscribeToCameraAsync_AfterTreeCells_SendsTheSameSubscribe()
    {
        // Server build 27502668 removed known_tree_cells (field 3) and keeps track of the cells itself,
        // so the cells a client has received must not change what it sends.
        var subscribes = new ConcurrentQueue<AppCameraSubscribe>();
        await using var server = new MockRustPlusServer(CaptureSubscribes(subscribes));
        server.Start();
        await using var client =
            new RustPlus(new DirectConnection(MockRustPlusServer.Host, server.Port, PlayerId, PlayerToken));
        await client.ConnectAsync().WaitAsync(Timeout);
        await client.SubscribeToCameraAsync("CAM01").WaitAsync(Timeout);

        await server.BroadcastAsync(MockResponses.CameraTreesBroadcast((5, 7), (9, 3)));
        await WaitForBroadcastsProcessedAsync(server, client);
        await client.SubscribeToCameraAsync("CAM01").WaitAsync(Timeout);

        // camera_id = "CAM01", version = 1, skip_rays = false. Unknown fields survive a protobuf-net
        // round trip, so a field 3 sent by the client would show up here.
        byte[] expected = [0x0A, 0x05, .. "CAM01"u8, 0x10, 0x01, 0x20, 0x00];
        Assert.Equal(2, subscribes.Count);
        Assert.All(subscribes, subscribe => Assert.Equal(expected, Serialize(subscribe)));
    }

    private static byte[] Serialize(AppCameraSubscribe subscribe)
    {
        using var stream = new MemoryStream();
        Serializer.Serialize(stream, subscribe);
        return stream.ToArray();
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
