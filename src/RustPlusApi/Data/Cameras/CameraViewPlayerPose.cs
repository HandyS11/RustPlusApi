namespace RustPlusApi.Data.Cameras;

/// <summary>How a player in a <see cref="CameraView"/> is posed (from <c>AppCameraView.PlayerPose</c>).
/// The server picks the first that applies, in the order sleeping, wounded, mounted, swimming, ducked.</summary>
public enum CameraViewPlayerPose
{
    /// <summary>Standing (or walking, running).</summary>
    Standing = 0,

    /// <summary>Crouching.</summary>
    Ducked = 1,

    /// <summary>Asleep: a disconnected player's body.</summary>
    Sleeping = 2,

    /// <summary>Wounded or incapacitated.</summary>
    Wounded = 3,

    /// <summary>Mounted on a seat, vehicle or animal.</summary>
    Mounted = 4,

    /// <summary>Swimming.</summary>
    Swimming = 5,
}
