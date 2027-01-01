namespace RustPlusApi.Data.Cameras;

/// <summary>
/// How a player, or a mannequin, in a <see cref="CameraView"/> looks: pose, body, clothing and what they
/// hold. Enough for a client with the game's assets to draw them.
/// </summary>
public sealed record CameraViewPlayer
{
    /// <summary>The player's pose. Always <see cref="CameraViewPlayerPose.Standing"/> for a
    /// mannequin.</summary>
    public CameraViewPlayerPose Pose { get; init; }

    /// <summary>Item ids of the clothing worn, in wear order, plus what a seat or held item makes the
    /// player wear.</summary>
    public IReadOnlyList<int> Wearing { get; init; } = [];

    /// <summary>For each <see cref="Wearing"/> entry, which variant of each randomised part the clothing
    /// shows (4 bits per part, top bit set), or <c>0</c> when it has none.</summary>
    public IReadOnlyList<uint> WearingParts { get; init; } = [];

    /// <summary>The player's model state flags (the game's <c>ModelState.Flag</c> bitmask), minus a few
    /// the server leaves out.</summary>
    public int ModelFlags { get; init; }

    /// <summary>The mount's pose type while mounted, otherwise <c>0</c>.</summary>
    public int MountPose { get; init; }

    /// <summary>The game's id for the prefab of the seat or vehicle the player is mounted on, or
    /// <c>0</c>.</summary>
    public uint MountPrefabId { get; init; }

    /// <summary>The <see cref="CameraViewEntity.EntityId"/> of what the player is mounted on, obscured
    /// the same way, or <c>0</c>.</summary>
    public ulong MountId { get; init; }

    /// <summary>How deep the player is in water, from 0 to 1 in steps of 0.1.</summary>
    public float WaterLevel { get; init; }

    /// <summary>Manifest hashes of the body part prefabs (head, torso, legs, feet, hands, hair).</summary>
    public IReadOnlyList<uint> BodyParts { get; init; } = [];

    /// <summary>Manifest hash of the skin set the body parts come from.</summary>
    public uint SkinSet { get; init; }

    /// <summary>Where the player looks up or down, in degrees, rounded to 2 degrees.</summary>
    public float LookPitch { get; init; }

    /// <summary>Id of the gesture the player is playing, or <c>0</c>.</summary>
    public uint Gesture { get; init; }

    /// <summary>The item in the player's hands, or <see langword="null"/> when they hold
    /// nothing.</summary>
    public CameraViewHeldItem? Held { get; init; }

    /// <summary>The last animation the held item played (the game's held-entity animation signal).</summary>
    public int HeldAction { get; init; }

    /// <summary>How many held-item animations have played; it changes each time one starts.</summary>
    public uint HeldActionCount { get; init; }

    /// <summary>Other items the player carries on their body, deployed or holstered.</summary>
    public IReadOnlyList<CameraViewHeldItem> Carried { get; init; } = [];
}
