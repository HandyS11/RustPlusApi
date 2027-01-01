namespace RustPlusApi.Data.Cameras;

/// <summary>
/// The entities a camera sees (mapped from the <c>AppCameraView</c> broadcast), streamed alongside the
/// ray frames when the server grants <see cref="CameraViewVersion.Entities"/> (Rust premium). The
/// server sends one per render, about 20 a second.
/// </summary>
/// <remarks>
/// Most views are deltas: <see cref="Entities"/> lists only the entities that appeared or changed, and
/// <see cref="RemovedEntityIds"/> the ones that left the view. A view with
/// <see cref="IsFullSnapshot"/> set lists every entity in view instead. The server sends one when a
/// client starts viewing and then every 10 seconds, so a client that missed deltas catches up. An entity
/// stays in view for about 2 seconds (40 renders) after the camera's rays last hit it. Players count only
/// within 30 m of the camera, and trees never do: they arrive cell by cell, like at
/// <see cref="CameraViewVersion.Rays"/>.
/// </remarks>
public record CameraView
{
    /// <summary>Vertical field-of-view of the camera, in degrees.</summary>
    public float VerticalFov { get; init; }

    /// <summary>World-space position of the camera. For a moving device such as a drone, the server
    /// extrapolates it from the last physics step.</summary>
    public Vector3 CameraPosition { get; init; } = new();

    /// <summary>World-space rotation of the camera as Euler angles in radians, extrapolated like
    /// <see cref="CameraPosition"/>.</summary>
    public Vector3 CameraRotation { get; init; } = new();

    /// <summary>The in-game hour, from 0 to 24 (12 when the server has no sky).</summary>
    public float Hour { get; init; }

    /// <summary>
    /// Whether <see cref="Entities"/> lists every entity in view rather than only the ones that changed.
    /// </summary>
    public bool IsFullSnapshot { get; init; }

    /// <summary>
    /// When the server described this view, in seconds on its own clock, if reported (since build
    /// 27502668). Comparable with <see cref="CameraFrame.Time"/>; only differences mean anything.
    /// </summary>
    public double? Time { get; init; }

    /// <summary>The entities that appeared or changed since the last view, or every entity in view when
    /// <see cref="IsFullSnapshot"/> is set.</summary>
    public IReadOnlyList<CameraViewEntity> Entities { get; init; } = [];

    /// <summary>Identifiers of the entities that left the view: destroyed, not hit by a ray for about
    /// 2 seconds, or players beyond 30 m.</summary>
    public IReadOnlyList<ulong> RemovedEntityIds { get; init; } = [];
}
