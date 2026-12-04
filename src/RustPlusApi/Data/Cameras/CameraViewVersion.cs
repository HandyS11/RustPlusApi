namespace RustPlusApi.Data.Cameras;

/// <summary>
/// Camera view versions a client can ask for with <see cref="CameraSubscribeOptions.ViewVersion"/>. The
/// server grants the lowest of the requested version, its own limit and what the account may see, and
/// reports it in <see cref="CameraInfo.Version"/>.
/// </summary>
public enum CameraViewVersion
{
    /// <summary>Ray data and trees: the <c>OnCameraRaysReceived</c> stream. Every server since build
    /// 27096015 serves it to everyone.</summary>
    Rays = 1,

    /// <summary>Ray data and trees plus the entities in view: the <c>OnCameraViewReceived</c> stream.
    /// Rust+ premium only. The server checks the paired Steam account with Facepunch and silently
    /// grants <see cref="Rays"/> to anyone else.</summary>
    Entities = 2,
}
