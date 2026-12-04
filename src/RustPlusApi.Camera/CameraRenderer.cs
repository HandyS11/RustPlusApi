using RustPlusApi.Data.Cameras;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace RustPlusApi.Camera;

/// <summary>
/// Renders the Rust+ camera ray stream into images. Create one per subscribed camera
/// (sized from <see cref="CameraInfo"/>), feed each <see cref="CameraFrame"/> via
/// <see cref="AddRays"/>, then call <see cref="Render"/> for the current image.
/// </summary>
/// <remarks>
/// Targets the camera protocol of Rust server build 27096015 and later. The ray decode and the
/// sampling order mirror the server's <c>RaycastOutputRangeCodeJob</c> and
/// <c>RaycastSamplePositionsJob</c>, and are pinned by round trips through a port of the server's
/// encoder; the colouring is ported from liamcottle/rustplus.js.
/// </remarks>
public sealed class CameraRenderer
{
    /// <summary>Largest width or height accepted. Bounds the sampling cycle, whose padding grows with
    /// the image's edges (a 1-pixel-high camera still walks 5 cycle entries per pixel).</summary>
    private const int MaxDimension = 32768;

    /// <summary>Largest pixel count accepted, bounding the per-pixel allocations and the per-render
    /// work. 4096 x 4096 is far above any real camera.</summary>
    private const int MaxPixels = 4096 * 4096;

    /// <summary>Marks a pixel no frame has painted yet. Packed rays are never negative.</summary>
    private const int Unpainted = -1;

    private static readonly float[][] Colours =
    [
        [0.5f, 0.5f, 0.5f], [0.8f, 0.7f, 0.7f], [0.3f, 0.7f, 1f], [0.6f, 0.6f, 0.6f],
        [0.7f, 0.7f, 0.7f], [0.8f, 0.6f, 0.4f], [1f, 0.4f, 0.4f], [1f, 0.1f, 0.1f],
    ];

    private static readonly Rgba32 SkyColour = new(208, 230, 252);
    private readonly int _height;
    private readonly SamplePattern _pattern;

    /// <summary>The latest packed ray seen at each pixel (row 0 at the bottom), or <see cref="Unpainted"/>.</summary>
    private readonly int[] _rays;

    private readonly int _width;

    /// <summary>Creates a renderer for a camera of the given dimensions.</summary>
    /// <param name="width">Camera image width in pixels, from <see cref="CameraInfo.Width"/>.</param>
    /// <param name="height">Camera image height in pixels, from <see cref="CameraInfo.Height"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> or
    /// <paramref name="height"/> is not positive or exceeds <see cref="MaxDimension"/>, or their
    /// product exceeds <see cref="MaxPixels"/>. The dimensions come from the server's camera
    /// subscribe reply, so they are untrusted: validating here keeps a hostile or on-path server
    /// from sizing an unbounded allocation.</exception>
    public CameraRenderer(int width, int height)
    {
        // Plain guards rather than ArgumentOutOfRangeException.ThrowIf*: those statics do not exist
        // on the netstandard2.0 target this library still ships.
        if (width is < 1 or > MaxDimension)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width), width, $"Camera width must be between 1 and {MaxDimension}.");
        }

        if (height is < 1 or > MaxDimension)
        {
            throw new ArgumentOutOfRangeException(
                nameof(height), height, $"Camera height must be between 1 and {MaxDimension}.");
        }

        if ((long)width * height > MaxPixels)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width), $"Camera dimensions {width}x{height} exceed the {MaxPixels}-pixel limit.");
        }

        _width = width;
        _height = height;
        _pattern = new SamplePattern(width, height);
        _rays = new int[width * height];
        for (var i = 0; i < _rays.Length; i++)
        {
            _rays[i] = Unpainted;
        }
    }

    /// <summary>
    /// Decodes a frame's ray data and paints its samples into the image buffer. Each frame carries the
    /// next slice of the camera's sampling cycle, so the image sharpens as frames arrive; a frame with
    /// no ray data changes nothing.
    /// </summary>
    /// <param name="frame">The camera frame whose ray data will be decoded.</param>
    /// <exception cref="InvalidDataException">The frame's ray data is malformed: an unknown encoding,
    /// a sample count outside the camera's sampling cycle, a range-coded frame without
    /// <see cref="CameraFrame.SampleCount"/>, data that ends early, or values out of range. The frame
    /// is decoded in full before anything is painted, so the image is left unchanged.</exception>
    public void AddRays(CameraFrame frame)
    {
        if (frame.RayData.Length == 0)
        {
            return;
        }

        var cycleLength = _pattern.CycleLength;
        var start = ((frame.SampleOffset % cycleLength) + cycleLength) % cycleLength;
        var rays = RayDataDecoder.Decode(frame.RayData, frame.SampleCount, start, _pattern);
        for (var j = 0; j < rays.Length; j++)
        {
            var pixel = _pattern.PixelAt((start + j) % cycleLength);
            if (pixel >= 0)
            {
                _rays[pixel] = rays[j];
            }
        }
    }

    /// <summary>Renders the accumulated samples to a PNG image. Pixels no frame has reached are transparent.</summary>
    public byte[] Render()
    {
        using var image = new Image<Rgba32>(_width, _height);

        for (var i = 0; i < _rays.Length; i++)
        {
            var ray = _rays[i];
            if (ray == Unpainted)
            {
                continue;
            }

            // Pixel rows count up from the bottom of the view; image rows count down from the top.
            image[i % _width, _height - 1 - (i / _width)] = Colour(ray);
        }

        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    /// <summary>
    /// Sky is a fixed colour; anything else is its material's palette colour (escape materials wrap
    /// modulo the palette), darkened by how far the surface faces away from the camera.
    /// </summary>
    /// <param name="ray">A packed ray: distance &lt;&lt; 16 | alignment &lt;&lt; 8 | material.</param>
    private static Rgba32 Colour(int ray)
    {
        if (ray == RayDataDecoder.Sky)
        {
            return SkyColour;
        }

        // Alignment is 0–63 and every palette entry is at most 1, so each channel fits a byte.
        var alignment = ((ray >> 8) & 63) / 63f;
        var palette = Colours[(ray & 255) % Colours.Length];
        return new Rgba32(
            (byte)(alignment * palette[0] * 255f),
            (byte)(alignment * palette[1] * 255f),
            (byte)(alignment * palette[2] * 255f));
    }
}
