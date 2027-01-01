namespace RustPlusApi.Data.Cameras;

/// <summary>A rotation as a unit quaternion, in Unity's component order.</summary>
public sealed record Quaternion
{
    /// <summary>The X component.</summary>
    public float X { get; init; }

    /// <summary>The Y component.</summary>
    public float Y { get; init; }

    /// <summary>The Z component.</summary>
    public float Z { get; init; }

    /// <summary>The W (scalar) component.</summary>
    public float W { get; init; }
}
