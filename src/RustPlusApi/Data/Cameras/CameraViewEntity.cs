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

    /// <summary>Skin id of the wallpaper on a building block's first side, or <c>0</c> without
    /// one.</summary>
    public ulong WallpaperSkin { get; init; }

    /// <summary>Skin id of the wallpaper on a building block's second side, or <c>0</c> without
    /// one.</summary>
    public ulong WallpaperSkin2 { get; init; }

    /// <summary>How far the first side's wallpaper is turned, in degrees.</summary>
    public float WallpaperRotation { get; init; }

    /// <summary>How far the second side's wallpaper is turned, in degrees.</summary>
    public float WallpaperRotation2 { get; init; }

    /// <summary>
    /// Local rotations of the entity's moving parts, in an order fixed per kind of entity: yaw then pitch
    /// for an auto-turret, a CCTV camera, an MLRS or a mounted weapon, for example. Empty for an entity
    /// without any.
    /// </summary>
    public IReadOnlyList<Quaternion> Pivots { get; init; } = [];

    /// <summary>
    /// Numbers that drive the entity's animation, whose meaning depends on the entity: a catapult's or
    /// mounted weapon's reload progress, a swing's angle, or a SAM site's pitch from 0 to 1, for example.
    /// Empty for an entity without any.
    /// </summary>
    public IReadOnlyList<float> Values { get; init; } = [];

    /// <summary>The last one-off animation the entity played, such as a weapon firing, numbered from 1
    /// per kind of entity; <c>0</c> when none has played.</summary>
    public int LastEvent { get; init; }

    /// <summary>How many one-off animations the entity has played; it changes each time one
    /// starts.</summary>
    public uint EventCount { get; init; }
}
