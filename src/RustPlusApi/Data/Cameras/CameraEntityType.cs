namespace RustPlusApi.Data.Cameras;

/// <summary>Type of an entity sampled in a camera frame (from <c>AppCameraRays.Entity.type</c>).</summary>
public enum CameraEntityType
{
    /// <summary>A tree. Servers before build 27096015 only: trees now arrive cell by cell.</summary>
    Tree = 1,

    /// <summary>A player.</summary>
    Player = 2,
}
