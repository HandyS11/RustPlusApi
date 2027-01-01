using RustPlusApi.Data.Cameras;
using RustPlusApi.Data.Events;
using AppCameraView = RustPlusContracts.AppCameraView;
using ProtoHeldAttachment = RustPlusContracts.AppCameraView.HeldAttachment;
using ProtoHeldItem = RustPlusContracts.AppCameraView.HeldItem;
using ProtoVisibleEntity = RustPlusContracts.AppCameraView.VisibleEntity;
using ProtoVisiblePlayer = RustPlusContracts.AppCameraView.VisiblePlayer;
using ProtoVector4 = RustPlusContracts.Vector4;

// ReSharper disable MemberCanBePrivate.Global

namespace RustPlusApi.Extensions;

/// <summary>
/// Mapping extensions from the protobuf camera view (view version 2) to <see cref="CameraView"/> and its
/// parts.
/// </summary>
/// <remarks>The server leaves a field out when it holds its default. That default is <c>0</c>, except for
/// a visible entity's <c>scale</c>, <c>fruit_scale</c> and <c>health</c>, whose default is <c>1</c>; the
/// mappers apply it.</remarks>
public static class AppCameraViewToModel
{
    /// <summary>Maps an <see cref="AppCameraView"/> broadcast to a <see cref="CameraView"/>.</summary>
    /// <param name="appCameraView">The protobuf camera view broadcast.</param>
    public static CameraView ToCameraView(this AppCameraView appCameraView) => Map<CameraView>(appCameraView);

    /// <summary>Maps an <see cref="AppCameraView"/> broadcast to a <see cref="CameraViewEventArg"/>.</summary>
    /// <param name="appCameraView">The protobuf camera view broadcast.</param>
    public static CameraViewEventArg ToCameraViewEvent(this AppCameraView appCameraView) =>
        Map<CameraViewEventArg>(appCameraView);

    /// <summary>Maps a protobuf visible entity to a <see cref="CameraViewEntity"/>.</summary>
    /// <param name="entity">The protobuf visible entity.</param>
    public static CameraViewEntity ToCameraViewEntity(this ProtoVisibleEntity entity)
    {
        return new CameraViewEntity
        {
            EntityId = entity.EntityId,
            PrefabId = entity.PrefabId,
            Position = entity.Position.ToVector3(),
            Rotation = entity.Rotation.ToVector3(),
            Scale = entity.ShouldSerializeScale() ? entity.Scale : 1f,
            Flags = entity.Flags,
            // The server writes a name for every entity, empty unless it is a player near the camera.
            Name = string.IsNullOrEmpty(entity.Name) ? null : entity.Name,
            Player = entity.Player?.ToCameraViewPlayer(),
            Grade = entity.Grade,
            Skin = entity.Skin,
            ModelState = entity.ModelState,
            Color = entity.Color,
            Spin = entity.Spin.ToVector3(),
            Aim = entity.Aim.ToVector3(),
            WindSpeed = entity.WindSpeed,
            WindAim = entity.WindAim,
            Model = entity.Model,
            Growth = entity.Growth,
            FruitScale = entity.ShouldSerializeFruitScale() ? entity.FruitScale : 1f,
            Health = entity.ShouldSerializeHealth() ? entity.Health : 1f,
            Variant = entity.Variant,
            Figure = entity.Figure?.ToCameraViewPlayer(),
            FigurePose = entity.FigurePose,
            CoatSeed = entity.CoatSeed,
            WallpaperSkin = entity.WallpaperSkin,
            WallpaperSkin2 = entity.WallpaperSkin2,
            WallpaperRotation = entity.WallpaperRotation,
            WallpaperRotation2 = entity.WallpaperRotation2,
            Pivots = [.. entity.Pivots.Select(ToQuaternion)],
            Values = entity.Values ?? [],
            LastEvent = entity.LastEvent,
            EventCount = entity.EventCount
        };
    }

    /// <summary>Maps protobuf visible entities to <see cref="CameraViewEntity"/> instances.</summary>
    /// <param name="entities">The protobuf visible entities.</param>
    public static CameraViewEntity[] ToCameraViewEntities(this IEnumerable<ProtoVisibleEntity> entities)
    {
        return [.. entities.Select(ToCameraViewEntity)];
    }

    /// <summary>Maps a protobuf visible player (a player or a mannequin) to a <see cref="CameraViewPlayer"/>.</summary>
    /// <param name="player">The protobuf visible player.</param>
    public static CameraViewPlayer ToCameraViewPlayer(this ProtoVisiblePlayer player)
    {
        return new CameraViewPlayer
        {
            Pose = (CameraViewPlayerPose)player.Pose,
            Wearing = player.Wearings ?? [],
            WearingParts = player.WearingParts ?? [],
            ModelFlags = player.ModelFlags,
            MountPose = player.MountPose,
            MountPrefabId = player.MountPrefabId,
            MountId = player.MountId,
            WaterLevel = player.WaterLevel,
            BodyParts = player.BodyParts ?? [],
            SkinSet = player.SkinSet,
            LookPitch = player.LookPitch,
            Gesture = player.Gesture,
            Held = player.Held?.ToCameraViewHeldItem(),
            HeldAction = player.HeldAction,
            HeldActionCount = player.HeldActionCount,
            Carried = [.. player.Carrieds.Select(ToCameraViewHeldItem)]
        };
    }

    /// <summary>Maps a protobuf held item to a <see cref="CameraViewHeldItem"/>.</summary>
    /// <param name="item">The protobuf held item.</param>
    public static CameraViewHeldItem ToCameraViewHeldItem(this ProtoHeldItem item)
    {
        return new CameraViewHeldItem
        {
            PrefabId = item.PrefabId,
            Flags = item.Flags,
            Attachments = [.. item.Attachments.Select(ToCameraViewHeldAttachment)],
            Holstered = item.Holstered
        };
    }

    /// <summary>Maps a protobuf held-item attachment to a <see cref="CameraViewHeldAttachment"/>.</summary>
    /// <param name="attachment">The protobuf attachment.</param>
    public static CameraViewHeldAttachment ToCameraViewHeldAttachment(this ProtoHeldAttachment attachment)
    {
        return new CameraViewHeldAttachment
        {
            PrefabId = attachment.PrefabId,
            Position = attachment.Position.ToVector3(),
            Rotation = attachment.Rotation.ToVector3(),
            Flags = attachment.Flags
        };
    }

    /// <summary>Maps a protobuf <see cref="ProtoVector4"/> that holds a rotation to a
    /// <see cref="Quaternion"/>.</summary>
    /// <param name="rotation">The protobuf vector (quaternion components).</param>
    public static Quaternion ToQuaternion(this ProtoVector4 rotation)
    {
        return new Quaternion
        {
            X = rotation.X, Y = rotation.Y, Z = rotation.Z, W = rotation.W
        };
    }

    /// <summary>Maps a camera view into <typeparamref name="T"/>, so the plain view and the event argument
    /// cannot drift apart.</summary>
    /// <typeparam name="T">The view type to build.</typeparam>
    /// <param name="appCameraView">The protobuf camera view broadcast.</param>
    private static T Map<T>(AppCameraView appCameraView)
        where T : CameraView, new()
    {
        return new T
        {
            VerticalFov = appCameraView.VerticalFov,
            CameraPosition = appCameraView.CameraPosition.ToVector3(),
            CameraRotation = appCameraView.CameraRotation.ToVector3(),
            Hour = appCameraView.Hour,
            IsFullSnapshot = appCameraView.AllEntities,
            Time = appCameraView.ShouldSerializeTime() ? appCameraView.Time : null,
            Entities = appCameraView.VisibleEntities.ToCameraViewEntities(),
            RemovedEntityIds = appCameraView.RemovedEntities ?? []
        };
    }
}
