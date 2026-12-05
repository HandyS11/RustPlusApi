namespace RustPlusApi.Data.Cameras;

/// <summary>A weapon mod (scope, silencer, …) on a <see cref="CameraViewHeldItem"/>.</summary>
public sealed record CameraViewHeldAttachment
{
    /// <summary>The attachment's prefab id.</summary>
    public uint PrefabId { get; init; }

    /// <summary>Position of the attachment relative to the held item, in metres.</summary>
    public Vector3 Position { get; init; } = new();

    /// <summary>Rotation of the attachment relative to the held item, as Euler angles in degrees.</summary>
    public Vector3 Rotation { get; init; } = new();

    /// <summary>The attachment entity's flags (the game's <c>BaseEntity.Flags</c> bitmask).</summary>
    public int Flags { get; init; }
}
