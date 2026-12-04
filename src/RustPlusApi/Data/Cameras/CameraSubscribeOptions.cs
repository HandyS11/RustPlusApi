namespace RustPlusApi.Data.Cameras;

/// <summary>Options for a camera subscribe beyond the camera identifier.</summary>
public sealed record CameraSubscribeOptions
{
    /// <summary>
    /// The newest camera view to ask for; <see cref="CameraViewVersion.Rays"/> by default. Asking for
    /// <see cref="CameraViewVersion.Entities"/> is never refused: an account without Rust+ premium is
    /// granted <see cref="CameraViewVersion.Rays"/> instead, so read <see cref="CameraInfo.Version"/>
    /// to learn what the server will stream.
    /// </summary>
    public CameraViewVersion ViewVersion { get; init; } = CameraViewVersion.Rays;

    /// <summary>
    /// Asks the server to stop the ray stream and send only the entities in view. Honoured only when the
    /// server grants <see cref="CameraViewVersion.Entities"/>; a subscription granted
    /// <see cref="CameraViewVersion.Rays"/> keeps streaming rays.
    /// </summary>
    public bool SkipRays { get; init; }
}
