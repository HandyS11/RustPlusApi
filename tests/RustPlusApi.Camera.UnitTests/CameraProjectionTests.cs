using System.Text.Json;
using RustPlusApi.Data.Cameras;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace RustPlusApi.Camera.UnitTests;

/// <summary>
/// Pins <see cref="CameraProjection"/>: projecting is the exact inverse of how the server aims each
/// pixel's ray (<c>RaycastRaySetupJob</c>), rotations follow the game engine's Euler order, and against
/// live frames a projected player lands on the pixels its rays hit.
/// </summary>
public class CameraProjectionTests
{
    private const float Tolerance = 1e-3f;

    private static readonly string FixturesDirectory = Path.Combine(AppContext.BaseDirectory, "Fixtures");

    private static readonly string[] SleeperFixtureIds = ["ptz01-sleeper1", "ptz01-sleeper2"];

    [Theory]
    [InlineData(320, 180, 65f)] // the server's default camera
    [InlineData(320, 180, 16.25f)] // a PTZ camera at full zoom
    [InlineData(160, 90, 90f)]
    [InlineData(7, 3, 30f)] // odd sizes: the image centre falls between pixels
    public void TryProject_TheServersRayForAPixel_LandsOnThatPixel(int width, int height, float fov)
    {
        // The server aims pixel (px, py), with py counted up from the bottom, along
        // ((px - w/2)/w * worldHeight * aspect, (py - h/2)/h * worldHeight, 1).
        var worldHeight = 2d * Math.Tan(Math.PI / 360d * fov);
        for (var py = 0; py < height; py += Math.Max(1, height / 7))
        {
            for (var px = 0; px < width; px += Math.Max(1, width / 9))
            {
                foreach (var distance in new[]
                         {
                             0.5, 10, 249
                         })
                {
                    var ray = new Vector3
                    {
                        X = (float)((px - (width / 2d)) / width * worldHeight * width / height * distance),
                        Y = (float)((py - (height / 2d)) / height * worldHeight * distance),
                        Z = (float)distance
                    };

                    Assert.True(CameraProjection.TryProject(ray, fov, width, height, out var x, out var y));

                    Assert.Equal(px, x, Tolerance);
                    Assert.Equal(height - 1 - py, y, Tolerance);
                }
            }
        }
    }

    [Theory]
    [InlineData(0f)] // level with the camera
    [InlineData(-1f)] // behind it
    [InlineData(float.NaN)]
    public void TryProject_PointNotInFront_ReturnsFalseAndNaN(float z)
    {
        var point = new Vector3
        {
            X = 1, Y = 1, Z = z
        };

        Assert.False(CameraProjection.TryProject(point, 65f, 320, 180, out var x, out var y));

        Assert.True(float.IsNaN(x));
        Assert.True(float.IsNaN(y));
    }

    [Theory]
    [InlineData(0, 90, 0, 0, 0, 1, 1, 0, 0)] // turned right a quarter: forward is world +x
    [InlineData(30, 0, 0, 0, 0, 1, 0, -0.5, 0.8660254)] // pitched 30° down: forward dips
    [InlineData(0, 0, 90, 1, 0, 0, 0, 1, 0)] // rolled a quarter: right is world +y
    [InlineData(90, 90, 0, 0, 1, 0, 1, 0, 0)] // pitch first, then yaw: up ends on world +x
    [InlineData(0, 90, 90, 1, 0, 0, 0, 1, 0)] // roll before yaw: right stays world +y
    public void CameraToWorld_FollowsTheEnginesEulerOrder(
        float pitchDeg,
        float yawDeg,
        float rollDeg,
        float cx,
        float cy,
        float cz,
        double wx,
        double wy,
        double wz)
    {
        // Rotations apply around z, then x, then y, all in radians.
        var rotation = Radians(pitchDeg, yawDeg, rollDeg);
        var camera = new Vector3
        {
            X = cx, Y = cy, Z = cz
        };

        var world = CameraProjection.CameraToWorld(camera, new Vector3(), rotation);

        Assert.Equal(wx, world.X, 1e-6);
        Assert.Equal(wy, world.Y, 1e-6);
        Assert.Equal(wz, world.Z, 1e-6);
    }

    [Fact]
    public void WorldToCamera_UndoesCameraToWorld()
    {
        for (var i = 0; i < 200; i++)
        {
            var position = Scattered(i, 1, 4000);
            var rotation = Scattered(i, 2, 7);
            var point = Scattered(i, 3, 300);

            var back = CameraProjection.WorldToCamera(
                CameraProjection.CameraToWorld(point, position, rotation), position, rotation);

            Assert.Equal(point.X, back.X, 0.01f);
            Assert.Equal(point.Y, back.Y, 0.01f);
            Assert.Equal(point.Z, back.Z, 0.01f);
        }
    }

    [Fact]
    public void TryProjectWorld_UsesTheViewsPoseAndFieldOfView()
    {
        // A camera at (100, 50, 100) turned right a quarter looks along world +x: a point 10 m ahead
        // lands in the middle, and 1 m to its right (world -z) moves right in the image.
        var view = new CameraView
        {
            VerticalFov = 65f,
            CameraPosition = new Vector3
            {
                X = 100, Y = 50, Z = 100
            },
            CameraRotation = Radians(0, 90, 0)
        };

        Assert.True(CameraProjection.TryProjectWorld(new Vector3
        {
            X = 110, Y = 50, Z = 100
        }, view, 320, 180, out var x, out var y));
        Assert.Equal(160f, x, Tolerance);
        Assert.Equal(89f, y, Tolerance);

        Assert.True(CameraProjection.TryProjectWorld(new Vector3
        {
            X = 110, Y = 50, Z = 99
        }, view, 320, 180, out var right, out _));
        Assert.True(right > x);

        Assert.False(CameraProjection.TryProjectWorld(new Vector3
        {
            X = 90, Y = 50, Z = 100
        }, view, 320, 180, out _, out _));
    }

    [Fact]
    public void TryProjectWorld_NullView_Throws()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            CameraProjection.TryProjectWorld(new Vector3(), null!, 320, 180, out _, out _));

        Assert.Equal("view", ex.ParamName);
    }

    [Fact]
    public void CameraToWorld_LiveSleeperSeenFromTwoHeadings_IsOnePoint()
    {
        // Live, 2026-12-04: a PTZ camera turned 40° between two captures of the same sleeping player.
        // Each frame places the player relative to the camera; turned back into world space with the
        // frame's own pose, every frame of both captures must agree on where the player lies.
        var points = SleeperFixtureIds
            .SelectMany(id => LoadFixture(id).Frames)
            .Select(frame => CameraProjection.CameraToWorld(
                frame.Entities.Single().Position, frame.CameraPosition, frame.CameraRotation))
            .ToList();

        var first = points[0];
        Assert.All(points, point =>
        {
            Assert.Equal(first.X, point.X, 0.05f);
            Assert.Equal(first.Y, point.Y, 0.05f);
            Assert.Equal(first.Z, point.Z, 0.05f);
        });
    }

    [Theory]
    [InlineData("ptz01-sleeper1")]
    [InlineData("ptz01-sleeper2")]
    public void TryProject_LiveSleeperBox_CoversThePixelsItsRaysHit(string fixtureId)
    {
        // The player's rays come back in the player material, which renders a deep red. A box drawn
        // around the player, from its position and bounds, must cover every one of those pixels.
        var fixture = LoadFixture(fixtureId);
        var renderer = new CameraRenderer(fixture.Width, fixture.Height);
        foreach (var frame in fixture.Frames)
        {
            renderer.AddRays(new CameraFrame
            {
                SampleOffset = frame.SampleOffset,
                SampleCount = frame.SampleCount,
                RayData = Convert.FromBase64String(frame.RayDataBase64)
            });
        }

        using var image = Image.Load<Rgba32>(renderer.Render());
        var last = fixture.Frames[^1];
        var (left, top, right, bottom) =
            ProjectUprightBox(last.Entities.Single(), last.VerticalFov, fixture.Width, fixture.Height);

        var playerPixels = 0;
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                if (!IsPlayerRed(image[x, y]))
                {
                    continue;
                }

                playerPixels++;
                Assert.InRange(x, left, right);
                Assert.InRange(y, top, bottom);
            }
        }

        Assert.True(playerPixels > 100, $"only {playerPixels} player pixels rendered");
    }

    /// <summary>The player material's palette entry is [1, 0.1, 0.1]; dimmed by alignment it stays a
    /// red with green and blue at a tenth of it, unlike metal's [1, 0.4, 0.4].</summary>
    /// <param name="pixel">The rendered pixel.</param>
    private static bool IsPlayerRed(Rgba32 pixel) =>
        pixel.A == 255 && pixel.R > 40 && pixel.G * 10 <= pixel.R * 1.5 && pixel.B * 10 <= pixel.R * 1.5;

    /// <summary>The image rectangle covering an upright box of the entity's size standing on its
    /// position, in the camera frame.</summary>
    /// <param name="entity">The entity to box.</param>
    /// <param name="fov">The vertical field of view, in degrees.</param>
    /// <param name="width">The image width.</param>
    /// <param name="height">The image height.</param>
    private static (float Left, float Top, float Right, float Bottom) ProjectUprightBox(
        CameraEntity entity,
        float fov,
        int width,
        int height)
    {
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        foreach (var dx in new[]
                 {
                     -0.5f, 0.5f
                 })
        {
            foreach (var dy in new[]
                     {
                         0f, 1f
                     })
            {
                foreach (var dz in new[]
                         {
                             -0.5f, 0.5f
                         })
                {
                    var corner = new Vector3
                    {
                        X = entity.Position.X + (dx * entity.Size.X),
                        Y = entity.Position.Y + (dy * entity.Size.Y),
                        Z = entity.Position.Z + (dz * entity.Size.Z)
                    };
                    Assert.True(CameraProjection.TryProject(corner, fov, width, height, out var x, out var y));
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
            }
        }

        return (left, top, right, bottom);
    }

    private static Vector3 Radians(float pitch, float yaw, float roll) => new()
    {
        X = pitch * MathF.PI / 180f, Y = yaw * MathF.PI / 180f, Z = roll * MathF.PI / 180f
    };

    /// <summary>The <paramref name="index"/>-th vector of a fixed, evenly scattered sequence, each axis
    /// within ±<paramref name="scale"/>/2: reproducible test inputs that cover the range without a random
    /// source.</summary>
    /// <param name="index">The position in the sequence.</param>
    /// <param name="salt">Separates sequences drawn for different inputs.</param>
    /// <param name="scale">The width of the range each axis spans.</param>
    private static Vector3 Scattered(int index, int salt, double scale) => new()
    {
        X = Spread(index, salt, 0.6180339887, scale),
        Y = Spread(index, salt, 0.7548776662, scale),
        Z = Spread(index, salt, 0.5698402910, scale)
    };

    private static float Spread(int index, int salt, double step, double scale)
    {
        var fraction = ((index + 1) * step * salt) + (salt * 0.1234567);
        return (float)((fraction - Math.Floor(fraction) - 0.5) * scale);
    }

    private static SleeperFixture LoadFixture(string fixtureId) =>
        JsonSerializer.Deserialize<SleeperFixture>(
            File.ReadAllText(Path.Combine(FixturesDirectory, $"{fixtureId}-frames.json")))
        ?? throw new InvalidOperationException($"{fixtureId}-frames.json deserialized to null");

#pragma warning disable CA1812 // instantiated by JsonSerializer.Deserialize<T>
    /// <summary>One live frame with its camera pose and the player it lists.</summary>
    /// <param name="SampleOffset">Where the frame's rays start in the sampling cycle.</param>
    /// <param name="SampleCount">How many rays the frame carries.</param>
    /// <param name="VerticalFov">The camera's vertical field of view, in degrees.</param>
    /// <param name="CameraPosition">The camera's world-space position.</param>
    /// <param name="CameraRotation">The camera's rotation, as Euler angles in radians.</param>
    /// <param name="Entities">The players the frame lists, in the camera frame.</param>
    /// <param name="RayDataBase64">The frame's ray data, base64-encoded.</param>
    private sealed record SleeperFrame(
        int SampleOffset,
        int? SampleCount,
        float VerticalFov,
        Vector3 CameraPosition,
        Vector3 CameraRotation,
        List<CameraEntity> Entities,
        string RayDataBase64);

    /// <summary>A live PTZ capture that sees the paired player asleep.</summary>
    /// <param name="Width">Camera image width in pixels.</param>
    /// <param name="Height">Camera image height in pixels.</param>
    /// <param name="Frames">The recorded frames, in arrival order.</param>
    private sealed record SleeperFixture(int Width, int Height, List<SleeperFrame> Frames);
#pragma warning restore CA1812
}
