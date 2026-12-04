using System.Text.Json;
using ProtoBuf;
using RustPlusApi.Data.Cameras;
using RustPlusApi.Extensions;
using RustPlusContracts;
using Xunit;

namespace RustPlusApi.UnitTests;

/// <summary>
/// Replays a live view version 2 stream: 13 seconds of a static CCTV camera (<c>CAM01</c>) recorded byte
/// for byte from a build 27133316 server on 2026-12-05, for an account with the Premium Pass. It holds
/// every view, the subscribe responses and the first 20 ray frames. The tests pin what the docs and the
/// mappers claim about the stream against what the server really sent.
/// </summary>
public class CameraViewLiveFixtureTests
{
    private static readonly Lazy<List<(double Time, AppMessage Message)>> Recorded = new(Load);

    private static IEnumerable<(double Time, AppCameraView View)> Views =>
        Recorded.Value.Where(m => m.Message.Broadcast?.CameraView is not null)
            .Select(m => (m.Time, m.Message.Broadcast.CameraView));

    private static IEnumerable<AppCameraView.VisibleEntity> RawEntities =>
        Views.SelectMany(v => v.View.VisibleEntities);

    [Fact]
    public void Subscribe_AskingForTheEntityView_IsGrantedVersion2()
    {
        // The initial subscribe and both renewals: the last response answers the unsubscribe.
        var granted = Recorded.Value
            .Select(m => m.Message.Response?.CameraSubscribeInfo)
            .OfType<AppCameraInfo>()
            .Select(info => info.ToCameraInfo().Version)
            .ToList();

        Assert.Equal([2u, 2u, 2u], granted);
    }

    [Fact]
    public void Views_ComeWithEveryRender_StartingAndRepeatingAFullSnapshotEveryTenSeconds()
    {
        var views = Views.Select(v => (v.Time, View: v.View.ToCameraView())).ToList();

        Assert.True(views.Count > 200, $"only {views.Count} views in 13 s");
        Assert.True(views[0].View.IsFullSnapshot);
        var snapshots = views.Where(v => v.View.IsFullSnapshot).Select(v => v.Time).ToList();
        Assert.Equal(2, snapshots.Count);
        Assert.InRange(snapshots[1] - snapshots[0], 9.5, 10.5);
    }

    [Fact]
    public void Views_DeltasFoldedOverTheFirstSnapshot_GiveTheNextSnapshot()
    {
        // What a client following the deltas holds must be exactly what the server lists when it
        // repeats the full set, and a delta only ever removes an entity the client has.
        var held = new Dictionary<ulong, CameraViewEntity>();
        var removals = 0;
        foreach (var view in Views.Select(v => v.View.ToCameraView()))
        {
            if (view.IsFullSnapshot && held.Count > 0)
            {
                var snapshot = view.Entities.ToDictionary(e => e.EntityId);
                Assert.Equal(snapshot.Keys.Order(), held.Keys.Order());
                Assert.All(snapshot.Values, e => Assert.Equal(
                    (e.PrefabId, e.Flags, e.Grade, e.Skin),
                    (held[e.EntityId].PrefabId, held[e.EntityId].Flags, held[e.EntityId].Grade,
                        held[e.EntityId].Skin)));
                Assert.True(removals > 0, "no delta removed anything");
                return;
            }

            foreach (var id in view.RemovedEntityIds)
            {
                Assert.True(held.Remove(id), $"removed {id}, which was not in view");
                removals++;
            }

            foreach (var entity in view.Entities)
            {
                held[entity.EntityId] = entity;
            }
        }

        Assert.Fail("no second snapshot in the recording");
    }

    [Fact]
    public void Views_EntitiesWithoutAName_MapToNoName()
    {
        // The server writes the name field for every entity, empty for anything but a player near the
        // camera; no player was in view here.
        Assert.All(RawEntities, e => Assert.Equal("", e.Name));
        Assert.All(RawEntities, e => Assert.True(e.ShouldSerializeName()));

        Assert.All(RawEntities, e => Assert.Null(e.ToCameraViewEntity().Name));
    }

    [Fact]
    public void Views_ScaleIsLeftOutOnlyWhenItIsExactlyOne()
    {
        var sent = RawEntities.Where(e => e.ShouldSerializeScale()).ToList();
        var leftOut = RawEntities.Where(e => !e.ShouldSerializeScale()).ToList();

        Assert.NotEmpty(sent);
        Assert.NotEmpty(leftOut);
        Assert.All(sent, e => Assert.NotEqual(1f, e.Scale));
        Assert.All(sent, e => Assert.Equal(e.Scale, e.ToCameraViewEntity().Scale));
        Assert.All(leftOut, e => Assert.Equal(1f, e.ToCameraViewEntity().Scale));
    }

    [Fact]
    public void Views_EntityRotationsAreDegrees_WhileTheCameraRotationIsRadians()
    {
        var rotations = RawEntities.Select(e => e.ToCameraViewEntity().Rotation)
            .SelectMany(r => (float[])[r.X, r.Y, r.Z])
            .ToList();
        // The engine's Euler angles run over [0, 360), give or take float noise around 0.
        Assert.All(rotations, angle => Assert.InRange(angle, -1f, 361f));
        Assert.Contains(rotations, angle => angle > 2 * MathF.PI);

        Assert.All(Views.Select(v => v.View.ToCameraView().CameraRotation),
            r => Assert.All((float[])[r.X, r.Y, r.Z], angle => Assert.InRange(angle, -2 * MathF.PI, 2 * MathF.PI)));
    }

    [Fact]
    public void Views_CameraPose_MatchesTheRayFrameOfTheSameRender()
    {
        // The server sends a render's rays and then its view: their camera pose must agree, so the
        // entities can be placed on the rays' image.
        CameraFrame? frame = null;
        var compared = 0;
        foreach (var (_, message) in Recorded.Value)
        {
            if (message.Broadcast?.CameraRays is { } rays)
            {
                frame = rays.ToCameraFrame();
                continue;
            }

            if (frame is null || message.Broadcast?.CameraView is not { } raw)
            {
                continue;
            }

            var view = raw.ToCameraView();
            Assert.Equal(frame.CameraPosition, view.CameraPosition);
            Assert.Equal(frame.CameraRotation, view.CameraRotation);
            Assert.Equal(frame.VerticalFov, view.VerticalFov);
            compared++;
        }

        Assert.True(compared >= 20, $"compared only {compared} views");
    }

    private static List<(double Time, AppMessage Message)> Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "cam01-view-v2.json");
        var recording = JsonSerializer.Deserialize<Recording>(File.ReadAllText(path))
                        ?? throw new InvalidOperationException("cam01-view-v2.json deserialized to null");
        return
        [
            .. recording.Messages.Select(m =>
            {
                using var stream = new MemoryStream(Convert.FromBase64String(m.Base64));
                return (m.T, Serializer.Deserialize<AppMessage>(stream));
            })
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
