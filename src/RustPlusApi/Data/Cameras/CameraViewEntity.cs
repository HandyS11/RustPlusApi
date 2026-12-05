namespace RustPlusApi.Data.Cameras;

/// <summary>
/// An entity in a <see cref="CameraView"/>: what it is (<see cref="PrefabId"/>), where it is, and the
/// state that changes how it looks. Fields that do not apply to the entity hold their default.
/// </summary>
/// <remarks>The server leaves a field out when it holds its default, which is <c>0</c> except for
/// <see cref="Scale"/>, <see cref="FruitScale"/> and <see cref="Health"/>, whose default is <c>1</c>.
/// These properties already apply those defaults.</remarks>
public sealed record CameraViewEntity
{
    /// <summary>
    /// Identifier of the entity, stable while the camera keeps rendering. The server obscures the real
    /// entity id with a key it picks each time the camera starts rendering, so do not match it against
    /// ids from other requests.
    /// </summary>
    public ulong EntityId { get; init; }

    /// <summary>The game's id for the entity's prefab: what kind of entity it is.</summary>
    public uint PrefabId { get; init; }

    /// <summary>World-space position. For a moving entity, the server extrapolates it from the last
    /// physics step.</summary>
    public Vector3 Position { get; init; } = new();

    /// <summary>World-space rotation as Euler angles in <b>degrees</b>. For a player, only the heading
    /// (Y), or the seat's rotation while mounted.</summary>
    public Vector3 Rotation { get; init; } = new();

    /// <summary>The entity's uniform scale; <c>1</c> by default.</summary>
    public float Scale { get; init; } = 1f;

    /// <summary>The entity's flags (the game's <c>BaseEntity.Flags</c> bitmask: on, open, locked,
    /// …).</summary>
    public int Flags { get; init; }

    /// <summary>A player's display name, sent only within 10 m of the camera by default.</summary>
    public string? Name { get; init; }

    /// <summary>How the player looks, for a player; otherwise <see langword="null"/>.</summary>
    public CameraViewPlayer? Player { get; init; }

    /// <summary>A building block's grade: 0 twigs, 1 wood, 2 stone, 3 metal, 4 armored.</summary>
    public int Grade { get; init; }

    /// <summary>A building block's skin id.</summary>
    public ulong Skin { get; init; }

    /// <summary>A building block's model state (which of its shapes it shows).</summary>
    public ulong ModelState { get; init; }

    /// <summary>A building block's custom colour index.</summary>
    public uint Color { get; init; }

    /// <summary>A spinning wheel's wheel rotation, as local Euler angles in degrees.</summary>
    public Vector3 Spin { get; init; } = new();

    /// <summary>Where an auto-turret aims, or which way an MLRS fires, as a direction vector.</summary>
    public Vector3 Aim { get; init; } = new();

    /// <summary>A wind turbine's speed scale.</summary>
    public float WindSpeed { get; init; }

    /// <summary>The heading a wind turbine faces, in degrees.</summary>
    public float WindAim { get; init; }

    /// <summary>A crop's growth-stage model (the game's resource id for it).</summary>
    public uint Model { get; init; }

    /// <summary>A crop's progress through its stage, from 0 to 1 in steps of 0.05.</summary>
    public float Growth { get; init; }

    /// <summary>A fruiting crop's fruit size, in steps of 0.05; <c>1</c> by default.</summary>
    public float FruitScale { get; init; } = 1f;

    /// <summary>A crop's health, from 0 to 1 in steps of 0.05; <c>1</c> by default.</summary>
    public float Health { get; init; } = 1f;

    /// <summary>
    /// A variant number whose meaning depends on the entity: an ice fence's style, a horse's breed (1 for
    /// the first), how far a constructable is built, a vehicle module's shown parts, or a farm animal's
    /// sex and coat shades.
    /// </summary>
    public int Variant { get; init; }

    /// <summary>A mannequin's clothing and body; otherwise <see langword="null"/>.</summary>
    public CameraViewPlayer? Figure { get; init; }

    /// <summary>A mannequin's pose index.</summary>
    public int FigurePose { get; init; }

    /// <summary>A farm animal's coat pattern seed, obscured like <see cref="EntityId"/>.</summary>
    public int CoatSeed { get; init; }
}
