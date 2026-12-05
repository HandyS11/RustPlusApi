using System.Text.Json;
using ProtoBuf;
using RustPlusApi.Data.Cameras;
using RustPlusApi.Extensions;
using Xunit;
using AppMessage = RustPlusContracts.AppMessage;

namespace RustPlusApi.Camera.UnitTests;

/// <summary>
/// Feeds a live view version 2 stream to <see cref="CameraScene"/> and <see cref="CameraProjection"/>:
/// 13 seconds of a static CCTV camera recorded on 2026-12-05 from a build 27133316 server (the fixture
/// <c>cam01-view-v2.json</c>, shared with the core mapper tests).
/// </summary>
public class CameraSceneLiveTests
{
    private static readonly Lazy<List<CameraView>> LiveViews = new(Load);

    [Fact]
    public void Apply_LiveViews_HoldsExactlyWhatTheServersNextSnapshotLists()
    {
        var scene = new CameraScene();
        var snapshots = 0;
        foreach (var view in LiveViews.Value)
        {
            if (view.IsFullSnapshot && ++snapshots == 2)
            {
                // Ten seconds of deltas after the first snapshot: the scene must already hold what the
                // server repeats in full.
                Assert.Equal(view.Entities.Select(e => e.EntityId).Order(),
                    scene.Entities.Select(e => e.EntityId).Order());
                Assert.All(view.Entities, e =>
                {
                    Assert.True(scene.TryGetEntity(e.EntityId, out var held));
                    Assert.Equal((e.PrefabId, e.Flags, e.Grade, e.Skin),
                        (held!.PrefabId, held.Flags, held.Grade, held.Skin));
                });
            }

            scene.Apply(view);
            Assert.True(scene.HasSnapshot);
        }

        Assert.Equal(2, snapshots);
        Assert.Same(LiveViews.Value[^1], scene.LatestView);
    }

    [Fact]
    public void TryProjectWorld_LiveScene_PlacesTheEntitiesTheRaysHitOnTheImage()
    {
        // Every entity in view was hit by one of the camera's rays, so it is in front of the camera.
        // An entity's origin can sit outside the image when only part of it shows, but nearly all of
        // them fall inside.
        var scene = new CameraScene();
        foreach (var view in LiveViews.Value)
        {
            scene.Apply(view);
        }

        var entities = scene.Entities;
        var inImage = 0;
        foreach (var entity in entities)
        {
            Assert.True(CameraProjection.TryProjectWorld(entity.Position, scene.LatestView!, 320, 180, out var x,
                out var y));
            if (x is >= -0.5f and < 319.5f && y is >= -0.5f and < 179.5f)
            {
                inImage++;
            }
        }

        Assert.True(entities.Count > 50, $"only {entities.Count} entities in view");
        Assert.True(inImage >= entities.Count * 9 / 10, $"{inImage} of {entities.Count} inside the image");
    }

    private static List<CameraView> Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "cam01-view-v2.json");
        var recording = JsonSerializer.Deserialize<Recording>(File.ReadAllText(path))
                        ?? throw new InvalidOperationException("cam01-view-v2.json deserialized to null");
        return
        [
            .. recording.Messages
                .Select(m =>
                {
                    using var stream = new MemoryStream(Convert.FromBase64String(m.Base64));
                    return Serializer.Deserialize<AppMessage>(stream).Broadcast?.CameraView;
                })
                .OfType<RustPlusContracts.AppCameraView>()
                .Select(view => view.ToCameraView())
        ];
    }

#pragma warning disable CA1812 // instantiated by JsonSerializer.Deserialize<T>
    /// <summary>One message as the server sent it.</summary>
    /// <param name="T">Seconds since the subscribe was sent.</param>
    /// <param name="Base64">The message's bytes, base64-encoded.</param>
    private sealed record RecordedMessage(double T, string Base64);

    /// <summary>A live recording of a camera's messages.</summary>
    /// <param name="CameraId">The camera subscribed to.</param>
    /// <param name="Messages">The messages, in arrival order.</param>
    private sealed record Recording(string CameraId, List<RecordedMessage> Messages);
#pragma warning restore CA1812
}
