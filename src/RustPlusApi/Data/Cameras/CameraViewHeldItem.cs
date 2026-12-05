namespace RustPlusApi.Data.Cameras;

/// <summary>An item a <see cref="CameraViewPlayer"/> holds or carries: a weapon, tool or shield.</summary>
public sealed record CameraViewHeldItem
{
    /// <summary>The held entity's prefab id.</summary>
    public uint PrefabId { get; init; }

    /// <summary>The held entity's flags (the game's <c>BaseEntity.Flags</c> bitmask).</summary>
    public int Flags { get; init; }

    /// <summary>The weapon mods attached to it.</summary>
    public IReadOnlyList<CameraViewHeldAttachment> Attachments { get; init; } = [];

    /// <summary>Whether a carried item is put away rather than deployed (in
    /// <see cref="CameraViewPlayer.Carried"/> only).</summary>
    public bool Holstered { get; init; }
}
