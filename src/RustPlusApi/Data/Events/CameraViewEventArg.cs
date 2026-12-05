using RustPlusApi.Data.Cameras;

namespace RustPlusApi.Data.Events;

/// <summary>
/// Event argument raised when a camera view broadcast (the entities in view, view version 2) is
/// received. Inherits all <see cref="CameraView"/> fields.
/// </summary>
public sealed record CameraViewEventArg : CameraView;
