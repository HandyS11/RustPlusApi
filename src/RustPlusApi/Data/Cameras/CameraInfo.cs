namespace RustPlusApi.Data.Cameras;

/// <summary>
/// Describes a subscribed camera (the reply to <c>SubscribeToCameraAsync</c>),
/// mapped from <c>AppCameraInfo</c>.
/// </summary>
public sealed record CameraInfo
{
    /// <summary>Render width of the camera, in pixels.</summary>
    public int Width { get; init; }

    /// <summary>Render height of the camera, in pixels.</summary>
    public int Height { get; init; }

    /// <summary>Near clip-plane distance.</summary>
    public float NearPlane { get; init; }

    /// <summary>Far clip-plane distance (maximum ray cast range).</summary>
    public float FarPlane { get; init; }

    /// <summary>Bitmask of inputs the camera accepts.</summary>
    public CameraControlFlags ControlFlags { get; init; }

    /// <summary>
    /// Camera view version the server granted: <c>1</c> for ray data and trees, <c>2</c> for those
    /// plus the entities in view (Rust+ premium subscribers only). <see langword="null"/> if the server
    /// is too old to report it.
    /// </summary>
    public uint? Version { get; init; }
}
