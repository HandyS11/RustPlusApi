using RustPlusApi.Camera;
using RustPlusApi.Data.Cameras;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace RustPlus.Camera.ConsoleApp.Utils;

/// <summary>
/// Marks what a camera sees on a <see cref="CameraRenderer"/> render, placed with
/// <see cref="CameraProjection"/>: a box around each player a ray frame lists (every view version), and
/// a cross on each entity of a <see cref="CameraScene"/> (view version 2, Rust+ premium).
/// </summary>
internal static class CameraOverlay
{
    private const int CrossArm = 3;

    private static readonly Rgba32 PlayerColor = new(255, 220, 0);
    private static readonly Rgba32 EntityColor = new(0, 220, 255);

    /// <summary>Draws the markers over a copy of <paramref name="png"/>.</summary>
    /// <param name="png">A render of the camera, as <see cref="CameraRenderer.Render"/> returns it.</param>
    /// <param name="frame">The latest ray frame, whose players get a box; or <see langword="null"/>.</param>
    /// <param name="view">The view the scene was last updated from, for the camera pose; or
    /// <see langword="null"/>.</param>
    /// <param name="entities">The scene's entities, each marked with a cross.</param>
    /// <param name="marked">How many markers landed in front of the camera.</param>
    /// <returns>The marked image, as PNG bytes.</returns>
    public static byte[] Draw(byte[] png,
        CameraFrame? frame,
        CameraView? view,
        IReadOnlyList<CameraViewEntity> entities,
        out int marked)
    {
        using var image = Image.Load<Rgba32>(png);
        marked = 0;

        foreach (var player in frame?.Entities ?? [])
        {
            if (TryProjectUprightBox(player, frame!.VerticalFov, image.Width, image.Height, out var box))
            {
                DrawRectangle(image, box, PlayerColor);
                marked++;
            }
        }

        if (view is not null)
        {
            foreach (var entity in entities)
            {
                if (CameraProjection.TryProjectWorld(entity.Position, view, image.Width, image.Height, out var x,
                        out var y))
                {
                    DrawCross(image, (int)MathF.Round(x), (int)MathF.Round(y),
                        entity.Player is null ? EntityColor : PlayerColor);
                    marked++;
                }
            }
        }

        using var output = new MemoryStream();
        image.SaveAsPng(output);
        return output.ToArray();
    }

    /// <summary>The image rectangle around an upright box of the player's size standing on its
    /// position: a frame's <see cref="CameraEntity.Position"/> is at the player's feet.</summary>
    /// <param name="player">The player, in the camera frame.</param>
    /// <param name="fov">The vertical field of view, in degrees.</param>
    /// <param name="width">The image width.</param>
    /// <param name="height">The image height.</param>
    /// <param name="box">The rectangle, in whole pixels.</param>
    /// <returns><see langword="false"/> when part of the box is behind the camera.</returns>
    private static bool TryProjectUprightBox(CameraEntity player,
        float fov,
        int width,
        int height,
        out Rectangle box)
    {
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        foreach (var corner in Corners(player))
        {
            if (!CameraProjection.TryProject(corner, fov, width, height, out var x, out var y))
            {
                box = default;
                return false;
            }

            left = MathF.Min(left, x);
            right = MathF.Max(right, x);
            top = MathF.Min(top, y);
            bottom = MathF.Max(bottom, y);
        }

        box = Rectangle.FromLTRB((int)MathF.Floor(left), (int)MathF.Floor(top), (int)MathF.Ceiling(right),
            (int)MathF.Ceiling(bottom));
        return true;
    }

    private static IEnumerable<Vector3> Corners(CameraEntity player)
    {
        foreach (var dx in (float[])[-0.5f, 0.5f])
        {
            foreach (var dy in (float[])[0f, 1f])
            {
                foreach (var dz in (float[])[-0.5f, 0.5f])
                {
                    yield return new Vector3
                    {
                        X = player.Position.X + (dx * player.Size.X),
                        Y = player.Position.Y + (dy * player.Size.Y),
                        Z = player.Position.Z + (dz * player.Size.Z)
                    };
                }
            }
        }
    }

    private static void DrawRectangle(Image<Rgba32> image, Rectangle box, Rgba32 color)
    {
        for (var x = box.Left; x <= box.Right; x++)
        {
            Plot(image, x, box.Top, color);
            Plot(image, x, box.Bottom, color);
        }

        for (var y = box.Top; y <= box.Bottom; y++)
        {
            Plot(image, box.Left, y, color);
            Plot(image, box.Right, y, color);
        }
    }

    private static void DrawCross(Image<Rgba32> image, int x, int y, Rgba32 color)
    {
        for (var d = -CrossArm; d <= CrossArm; d++)
        {
            Plot(image, x + d, y, color);
            Plot(image, x, y + d, color);
        }
    }

    /// <summary>Sets one pixel, skipping any outside the image: markers may straddle its edge.</summary>
    /// <param name="image">The image to draw on.</param>
    /// <param name="x">The column.</param>
    /// <param name="y">The row.</param>
    /// <param name="color">The colour.</param>
    private static void Plot(Image<Rgba32> image, int x, int y, Rgba32 color)
    {
        if (x >= 0 && y >= 0 && x < image.Width && y < image.Height)
        {
            image[x, y] = color;
        }
    }
}
