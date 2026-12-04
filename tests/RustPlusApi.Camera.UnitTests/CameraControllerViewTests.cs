using RustPlusApi.Data;
using RustPlusApi.Data.Cameras;
using RustPlusApi.Data.Events;
using Xunit;

namespace RustPlusApi.Camera.UnitTests;

/// <summary>
/// The entity view side of <see cref="CameraController"/>: which options it subscribes and renews
/// with, how it reports the granted version, and how views reach <see cref="CameraController.Scene"/>
/// and <see cref="CameraController.OnViewReceived"/>. Driven through <see cref="FakeRustPlus"/>.
/// </summary>
public sealed class CameraControllerViewTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static readonly CameraSubscribeOptions EntitiesOnly = new()
    {
        ViewVersion = CameraViewVersion.Entities, SkipRays = true
    };

    private static FakeRustPlus Granting(uint? version) => new()
    {
        OnSubscribe = (_, _) => Task.FromResult(new Response<CameraInfo?>
        {
            IsSuccess = true,
            Data = FakeRustPlus.DroneInfo with
            {
                Version = version
            }
        })
    };

    private static async Task<CameraController> SubscribeAsync(FakeRustPlus client,
        CameraSubscribeOptions options,
        TimeSpan interval)
    {
        var response = await CameraController.SubscribeAsync(client, "PTZ01", options, interval).WaitAsync(Timeout);
        Assert.True(response.IsSuccess);
        return response.Data!;
    }

    [Fact]
    public async Task SubscribeAsync_WithoutOptions_AsksForRaysOnly()
    {
        var client = new FakeRustPlus();

        var response = await CameraController.SubscribeAsync(client, "PTZ01", TimeSpan.Zero).WaitAsync(Timeout);
        await using var controller = response.Data!;

        Assert.Equal(new CameraSubscribeOptions(), Assert.Single(client.SubscribedOptions));
        Assert.Equal(CameraViewVersion.Rays, controller.Options.ViewVersion);
        Assert.False(controller.Options.SkipRays);
    }

    [Fact]
    public async Task SubscribeAsync_SendsTheOptions_OnTheSubscribeAndEveryRenewal()
    {
        var client = new FakeRustPlus();

        await using var controller = await SubscribeAsync(client, EntitiesOnly, TimeSpan.FromMilliseconds(20));

        var deadline = DateTime.UtcNow + Timeout;
        while (DateTime.UtcNow < deadline && client.SubscribeCount < 3)
        {
            await Task.Delay(10);
        }

        Assert.True(client.SubscribeCount >= 3, "the keep-alive did not renew twice in time");
        Assert.All(client.SubscribedOptions, options => Assert.Same(EntitiesOnly, options));
        Assert.Same(EntitiesOnly, controller.Options);
    }

    [Fact]
    public async Task SubscribeAsync_NullOptions_Throws()
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            CameraController.SubscribeAsync(new FakeRustPlus(), "PTZ01", (CameraSubscribeOptions)null!));

        Assert.Equal("options", ex.ParamName);
    }

    [Theory]
    [InlineData(null, false)] // a server from before view versions
    [InlineData(1u, false)] // asked for entities without Rust+ premium: downgraded to rays
    [InlineData(2u, true)]
    [InlineData(3u, true)] // a later version still carries the entity view
    public async Task HasEntityView_FollowsTheGrantedVersion(uint? granted, bool expected)
    {
        await using var controller = await SubscribeAsync(Granting(granted), EntitiesOnly, TimeSpan.Zero);

        Assert.Equal(expected, controller.HasEntityView);
    }

    [Fact]
    public async Task HasEntityView_FollowsARenewalThatGrantsAnotherVersion()
    {
        // Granted the entity view at first, then rays only from the first renewal on: say the
        // account's Rust+ premium lapsed. The controller reads the version from each renewal's info.
        var client = new FakeRustPlus
        {
            OnSubscribe = static (call, _) => Task.FromResult(new Response<CameraInfo?>
            {
                IsSuccess = true,
                Data = FakeRustPlus.DroneInfo with
                {
                    Version = call == 1 ? 2u : 1u
                }
            })
        };

        await using var controller = await SubscribeAsync(client, EntitiesOnly, TimeSpan.FromMilliseconds(20));
        Assert.True(controller.HasEntityView);

        var deadline = DateTime.UtcNow + Timeout;
        while (DateTime.UtcNow < deadline && controller.HasEntityView)
        {
            await Task.Delay(10);
        }

        Assert.False(controller.HasEntityView);
        Assert.Equal(1u, controller.Info.Version);
    }

    [Fact]
    public async Task IncomingView_IsAppliedToTheScene_BeforeOnViewReceived()
    {
        var client = Granting(2);
        await using var controller = await SubscribeAsync(client, EntitiesOnly, TimeSpan.Zero);
        var view = new CameraViewEventArg
        {
            IsFullSnapshot = true,
            Entities =
            [
                new CameraViewEntity
                {
                    EntityId = 42
                }
            ]
        };

        CameraViewEventArg? received = null;
        var sceneHadIt = false;
        controller.OnViewReceived += (sender, e) =>
        {
            Assert.Same(controller, sender);
            received = e;
            sceneHadIt = controller.Scene.TryGetEntity(42, out _);
        };

        client.RaiseView(view);

        Assert.Same(view, received);
        Assert.True(sceneHadIt);
        Assert.Same(view, controller.Scene.LatestView);
    }

    [Fact]
    public async Task IncomingView_StillReachesTheScene_WhenNothingIsSubscribedToOnViewReceived()
    {
        var client = Granting(2);
        await using var controller = await SubscribeAsync(client, EntitiesOnly, TimeSpan.Zero);

        client.RaiseView(new CameraViewEventArg
        {
            IsFullSnapshot = true
        });

        Assert.True(controller.Scene.HasSnapshot);
    }

    [Fact]
    public async Task DisposeAsync_StopsListeningForViews()
    {
        var client = Granting(2);
        var controller = await SubscribeAsync(client, EntitiesOnly, TimeSpan.Zero);
        Assert.True(client.HasViewSubscribers);

        await controller.DisposeAsync();

        Assert.False(client.HasViewSubscribers);
    }
}
