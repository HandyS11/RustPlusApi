namespace RustPlusApi.Data.Cameras;

/// <summary>
/// A player the camera's rays have hit, from <see cref="CameraFrame.Entities"/>. Placed relative to the
/// camera, so it can be drawn over the ray image without knowing where the camera is.
/// </summary>
public sealed record CameraEntity
{
    /// <summary>
    /// Identifier of the entity, stable while the camera keeps rendering. The server obscures the real
    /// entity id with a key it picks each time the camera starts rendering, so do not match it against
    /// ids from other requests.
    /// </summary>
    public ulong EntityId { get; init; }

    /// <summary>The kind of entity: <see cref="CameraEntityType.Player"/> since build 27096015.</summary>
    public CameraEntityType Type { get; init; }

    /// <summary>Position of the entity in the camera's frame, in metres: x right, y up, z forward.</summary>
    public Vector3 Position { get; init; } = new();

    /// <summary>
    /// Rotation between the entity and the camera as Euler angles in radians: the server sends the
    /// inverse of the entity's rotation multiplied by the camera's.
    /// </summary>
    public Vector3 Rotation { get; init; } = new();

    /// <summary>Size of the entity's bounds scaled by its local scale, in metres.</summary>
    public Vector3 Size { get; init; } = new();

    /// <summary>The player's display name; sent only within 10 m of the camera by default.</summary>
    public string? Name { get; init; }
}
