namespace RustPlusApi.Data.Cameras;

/// <summary>
/// A single camera frame streamed from the server (mapped from the <c>AppCameraRays</c>
/// broadcast). Carries the compressed depth/material <see cref="RayData"/> for the next slice of the
/// camera's sampling cycle, plus the entities in view; turning it into an image is the job of the
/// separate <c>RustPlusApi.Camera</c> rendering package.
/// </summary>
public record CameraFrame
{
    /// <summary>Vertical field-of-view of the camera, in degrees.</summary>
    public float VerticalFov { get; init; }

    /// <summary>
    /// Position in the camera's sampling cycle where this frame's rays begin. The cycle visits every
    /// pixel once in a fixed tile pattern; frames walk it continuously, wrapping at its end.
    /// </summary>
    public int SampleOffset { get; init; }

    /// <summary>
    /// The frame's rays (distance, surface alignment and material per sample). The first byte selects
    /// the encoding: <c>0</c> for adaptive range coding, <c>1</c> for 3 stored bytes per ray.
    /// </summary>
    public byte[] RayData { get; init; } = [];

    /// <summary>
    /// How far the viewing player is from the camera, as a fraction (0–1) of the device's control
    /// range; <c>0</c> when the server cannot place the viewer.
    /// </summary>
    public float Distance { get; init; }

    /// <summary>Entities visible in this frame.</summary>
    public IEnumerable<CameraEntity> Entities { get; init; } = [];

    /// <summary>In-game time of day when the frame was captured, if reported.</summary>
    public float? TimeOfDay { get; init; }

    /// <summary>World-space position of the camera, if reported.</summary>
    public Vector3? CameraPosition { get; init; }

    /// <summary>World-space rotation of the camera, if reported.</summary>
    public Vector3? CameraRotation { get; init; }

    /// <summary>World-space rotation the frame's rays were sampled with, if reported.</summary>
    public Vector3? SampleRotation { get; init; }

    /// <summary>Number of rays encoded in <see cref="RayData"/>, if reported.</summary>
    public int? SampleCount { get; init; }

    /// <summary>
    /// Furthest, in pixels per axis, the server moved each ray within its pixel, if reported.
    /// <c>0</c> means the server has jitter disabled.
    /// </summary>
    public float? SampleJitter { get; init; }

    /// <summary>Seed of the per-ray jitter offsets for this frame, if reported.</summary>
    public uint? JitterSeed { get; init; }
}
