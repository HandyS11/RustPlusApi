using ProtoBuf;
using RustPlusApi.Data.Cameras;
using RustPlusApi.Extensions;
using RustPlusApi.MockServer;
using RustPlusContracts;
using Xunit;
using ProtoVector3 = RustPlusContracts.Vector3;

namespace RustPlusApi.UnitTests;

/// <summary>
/// Pins the camera view (view version 2) mappers: every field reaches its model, absent fields take the
/// server's defaults (<c>1</c> for scale, fruit scale and health), and bytes laid out the way the
/// server's own serializer writes them parse to the expected view.
/// </summary>
public class CameraViewMapperTests
{
    [Fact]
    public void ToCameraView_MapsPoseFovHourSnapshotAndRemovals()
    {
        var view = MockResponses.CameraViewBroadcast().CameraView.ToCameraView();

        Assert.Equal(65f, view.VerticalFov);
        Assert.Equal(new Data.Cameras.Vector3
        {
            X = 10, Y = 20, Z = 30
        }, view.CameraPosition);
        Assert.Equal(1.5f, view.CameraRotation.Y);
        Assert.Equal(13.5f, view.Hour);
        Assert.True(view.IsFullSnapshot);
        Assert.Equal([101UL, 102UL], view.Entities.Select(e => e.EntityId));
        Assert.Equal([77UL], view.RemovedEntityIds);
    }

    [Fact]
    public void ToCameraViewEvent_CarriesTheSameViewAsToCameraView()
    {
        var proto = MockResponses.CameraViewBroadcast().CameraView;

        var view = proto.ToCameraView();
        var e = proto.ToCameraViewEvent();

        Assert.Equal(view.VerticalFov, e.VerticalFov);
        Assert.Equal(view.CameraPosition, e.CameraPosition);
        Assert.Equal(view.CameraRotation, e.CameraRotation);
        Assert.Equal(view.Hour, e.Hour);
        Assert.Equal(view.IsFullSnapshot, e.IsFullSnapshot);
        // The records hold arrays, which compare by reference: compare what they contain.
        Assert.Equal(view.Entities.Select(x => x.EntityId), e.Entities.Select(x => x.EntityId));
        Assert.Equal(view.Entities[0].Player!.Wearing, e.Entities[0].Player!.Wearing);
        Assert.Equal(view.RemovedEntityIds, e.RemovedEntityIds);
    }

    [Fact]
    public void ToCameraViewEntity_Player_MapsLooksAndHeldItem()
    {
        var player = MockResponses.CameraViewBroadcast().CameraView.ToCameraView().Entities[0];

        Assert.Equal(4108440852u, player.PrefabId);
        Assert.Equal(270f, player.Rotation.Y);
        Assert.Equal("Survivor", player.Name);
        Assert.Null(player.Figure);
        var looks = Assert.IsType<CameraViewPlayer>(player.Player);
        Assert.Equal(CameraViewPlayerPose.Ducked, looks.Pose);
        Assert.Equal([-1022661119, 1751045826], looks.Wearing);
        Assert.Equal([0x80000012u, 0u], looks.WearingParts);
        Assert.Equal([11u, 22u, 33u], looks.BodyParts);
        Assert.Equal(44u, looks.SkinSet);
        Assert.Equal(-12f, looks.LookPitch);
        Assert.Empty(looks.Carried);
        var held = Assert.IsType<CameraViewHeldItem>(looks.Held);
        Assert.Equal(1001u, held.PrefabId);
        Assert.Equal(4, held.Flags);
        Assert.False(held.Holstered);
        var attachment = Assert.Single(held.Attachments);
        Assert.Equal(2002u, attachment.PrefabId);
        Assert.Equal(0.3f, attachment.Position.Z);
    }

    [Fact]
    public void ToCameraViewEntity_EveryScalarField_ReachesTheModel()
    {
        var entity = new AppCameraView.VisibleEntity
        {
            EntityId = 1,
            PrefabId = 2,
            Scale = 0.5f,
            Flags = 3,
            Grade = 4,
            Skin = 5,
            ModelState = 6,
            Color = 7,
            Spin = Vector(8, 9, 10),
            Aim = Vector(0, 0, 1),
            WindSpeed = 11,
            WindAim = 12,
            Model = 13,
            Growth = 0.25f,
            FruitScale = 0.75f,
            Health = 0f,
            Variant = 14,
            Figure = new AppCameraView.VisiblePlayer
            {
                Wearings = [15]
            },
            FigurePose = 16,
            CoatSeed = -17,
            WallpaperSkin = 18,
            WallpaperSkin2 = 19,
            WallpaperRotation = 90,
            WallpaperRotation2 = 180,
            Pivots =
            {
                new Vector4
                {
                    X = 0.1f, Y = 0.2f, Z = 0.3f, W = 0.9f
                },
                new Vector4
                {
                    W = 1
                }
            },
            Values = [0.5f, 0f],
            LastEvent = 1,
            EventCount = 20
        };

        var model = entity.ToCameraViewEntity();

        Assert.Equal(0.5f, model.Scale);
        Assert.Equal(3, model.Flags);
        Assert.Equal(4, model.Grade);
        Assert.Equal(5UL, model.Skin);
        Assert.Equal(6UL, model.ModelState);
        Assert.Equal(7u, model.Color);
        Assert.Equal(new Data.Cameras.Vector3
        {
            X = 8, Y = 9, Z = 10
        }, model.Spin);
        Assert.Equal(1f, model.Aim.Z);
        Assert.Equal(11f, model.WindSpeed);
        Assert.Equal(12f, model.WindAim);
        Assert.Equal(13u, model.Model);
        Assert.Equal(0.25f, model.Growth);
        Assert.Equal(0.75f, model.FruitScale);
        // Sent explicitly, so 0 is the crop's real health, not the absent-field default of 1.
        Assert.Equal(0f, model.Health);
        Assert.Equal(14, model.Variant);
        Assert.Equal([15], Assert.IsType<CameraViewPlayer>(model.Figure).Wearing);
        Assert.Equal(16, model.FigurePose);
        Assert.Equal(-17, model.CoatSeed);
        Assert.Equal(18UL, model.WallpaperSkin);
        Assert.Equal(19UL, model.WallpaperSkin2);
        Assert.Equal(90f, model.WallpaperRotation);
        Assert.Equal(180f, model.WallpaperRotation2);
        Assert.Equal(
            [
                new Quaternion
                {
                    X = 0.1f, Y = 0.2f, Z = 0.3f, W = 0.9f
                },
                new Quaternion
                {
                    W = 1
                }
            ],
            model.Pivots);
        Assert.Equal([0.5f, 0f], model.Values);
        Assert.Equal(1, model.LastEvent);
        Assert.Equal(20u, model.EventCount);
        Assert.Null(model.Player);
        Assert.Null(model.Name);
    }

    [Fact]
    public void ToCameraViewEntity_EmptyName_IsNull()
    {
        // The server writes the name of every entity it describes, as "" for all but players within
        // the name distance (seen live on 2026-12-05): an empty name is no name.
        var entity = new AppCameraView.VisibleEntity
        {
            EntityId = 1, Name = ""
        };
        Assert.True(entity.ShouldSerializeName());

        Assert.Null(entity.ToCameraViewEntity().Name);
    }

    [Fact]
    public void ToCameraViewEntity_AbsentFields_TakeTheServerDefaults()
    {
        var model = new AppCameraView.VisibleEntity().ToCameraViewEntity();

        // The server leaves out scale, fruit scale and health when they are 1.
        Assert.Equal(1f, model.Scale);
        Assert.Equal(1f, model.FruitScale);
        Assert.Equal(1f, model.Health);
        Assert.Equal(0UL, model.EntityId);
        Assert.Equal(0, model.Grade);
        Assert.Equal(new Data.Cameras.Vector3(), model.Position);
        Assert.Equal(new Data.Cameras.Vector3(), model.Spin);
        Assert.Empty(model.Pivots);
        Assert.Empty(model.Values);
        Assert.Null(model.Player);
        Assert.Null(model.Figure);
    }

    [Fact]
    public void ToCameraViewPlayer_AbsentRepeatedFields_AreEmpty()
    {
        var player = new AppCameraView.VisiblePlayer().ToCameraViewPlayer();

        Assert.Equal(CameraViewPlayerPose.Standing, player.Pose);
        Assert.Empty(player.Wearing);
        Assert.Empty(player.WearingParts);
        Assert.Empty(player.BodyParts);
        Assert.Empty(player.Carried);
        Assert.Null(player.Held);
    }

    [Fact]
    public void ToCameraViewPlayer_MapsCarriedItemsAndActions()
    {
        var player = new AppCameraView.VisiblePlayer
        {
            Pose = AppCameraView.PlayerPose.Mounted,
            ModelFlags = 18,
            MountPose = 19,
            MountPrefabId = 24,
            MountId = 25,
            WaterLevel = 0.4f,
            Gesture = 20,
            HeldAction = 21,
            HeldActionCount = 22,
            Carrieds =
            {
                new AppCameraView.HeldItem
                {
                    PrefabId = 23, Holstered = true
                }
            }
        }.ToCameraViewPlayer();

        Assert.Equal(CameraViewPlayerPose.Mounted, player.Pose);
        Assert.Equal(18, player.ModelFlags);
        Assert.Equal(19, player.MountPose);
        Assert.Equal(24u, player.MountPrefabId);
        Assert.Equal(25UL, player.MountId);
        Assert.Equal(0.4f, player.WaterLevel);
        Assert.Equal(20u, player.Gesture);
        Assert.Equal(21, player.HeldAction);
        Assert.Equal(22u, player.HeldActionCount);
        var carried = Assert.Single(player.Carried);
        Assert.Equal(23u, carried.PrefabId);
        Assert.True(carried.Holstered);
        Assert.Empty(carried.Attachments);
    }

    [Fact]
    public void ToCameraView_Time_IsMappedOnlyWhenReported()
    {
        // time arrived in server build 27502668; an older server does not send it.
        var proto = new AppCameraView();
        Assert.Null(proto.ToCameraView().Time);
        Assert.Null(proto.ToCameraViewEvent().Time);

        proto.Time = 86_400.125;

        Assert.Equal(86_400.125, proto.ToCameraView().Time);
        Assert.Equal(86_400.125, proto.ToCameraViewEvent().Time);
    }

    [Fact]
    public void ToCameraView_AbsentRemovedEntities_IsEmpty()
    {
        var view = new AppCameraView().ToCameraView();

        Assert.Empty(view.RemovedEntityIds);
        Assert.Empty(view.Entities);
        Assert.False(view.IsFullSnapshot);
    }

    [Fact]
    public void ToCameraView_BytesAsTheServerWritesThem_ParseToTheExpectedView()
    {
        // Laid out like the decompiled server's serializer: default-valued fields left out (so no
        // scale, fruit scale or health), repeated scalars unpacked, and a negative item id written as a
        // 10-byte varint.
        var vector = Concat(Fixed32(1, 1.5f), Fixed32(2, 2.5f), Fixed32(3, -3.5f));
        var looks = Concat(
            Varint(1, (ulong)AppCameraView.PlayerPose.Sleeping),
            Varint(2, unchecked((ulong)-1022661119L)),
            Varint(2, 1751045826),
            Varint(6, 11),
            Varint(14, 0x80000012));
        var entity = Concat(
            Varint(1, 0xDEADBEEFCAFEUL),
            Varint(2, 4108440852),
            LengthDelimited(3, vector),
            Varint(6, 0x2),
            LengthDelimited(11, "Sleeper"u8.ToArray()),
            LengthDelimited(12, looks));
        var bytes = Concat(
            Fixed32(1, 65f),
            LengthDelimited(2, vector),
            Fixed32(4, 8.25f),
            LengthDelimited(5, entity),
            Varint(6, 7),
            Varint(6, 8),
            Varint(7, 1));

        var view = Serializer.Deserialize<AppCameraView>(new MemoryStream(bytes)).ToCameraView();

        Assert.Equal(65f, view.VerticalFov);
        Assert.Equal(-3.5f, view.CameraPosition.Z);
        Assert.Equal(new Data.Cameras.Vector3(), view.CameraRotation);
        Assert.Equal(8.25f, view.Hour);
        Assert.True(view.IsFullSnapshot);
        Assert.Equal([7UL, 8UL], view.RemovedEntityIds);
        var sleeper = Assert.Single(view.Entities);
        Assert.Equal(0xDEADBEEFCAFEUL, sleeper.EntityId);
        Assert.Equal(4108440852u, sleeper.PrefabId);
        Assert.Equal(2.5f, sleeper.Position.Y);
        Assert.Equal(1f, sleeper.Scale);
        Assert.Equal(1f, sleeper.Health);
        Assert.Equal(1f, sleeper.FruitScale);
        Assert.Equal(2, sleeper.Flags);
        Assert.Equal("Sleeper", sleeper.Name);
        var player = Assert.IsType<CameraViewPlayer>(sleeper.Player);
        Assert.Equal(CameraViewPlayerPose.Sleeping, player.Pose);
        Assert.Equal([-1022661119, 1751045826], player.Wearing);
        Assert.Equal([11u], player.BodyParts);
        Assert.Equal([0x80000012u], player.WearingParts);
    }

    [Fact]
    public void CameraViewVersion_MatchesTheProtocolNumbers()
    {
        Assert.Equal(1, (int)CameraViewVersion.Rays);
        Assert.Equal(2, (int)CameraViewVersion.Entities);
    }

    [Fact]
    public void CameraViewPlayerPose_MatchesTheProtocolEnum()
    {
        foreach (var pose in Enum.GetValues<AppCameraView.PlayerPose>())
        {
            Assert.Equal(pose.ToString(), ((CameraViewPlayerPose)(int)pose).ToString());
        }

        Assert.Equal(Enum.GetValues<AppCameraView.PlayerPose>().Length,
            Enum.GetValues<CameraViewPlayerPose>().Length);
    }

    private static ProtoVector3 Vector(float x, float y, float z) => new()
    {
        X = x, Y = y, Z = z
    };

    private static byte[] Concat(params byte[][] parts) => [.. parts.SelectMany(part => part)];

    private static byte[] Varint(int field, ulong value) => [.. RawVarint((ulong)(field << 3)), .. RawVarint(value)];

    private static byte[] Fixed32(int field, float value) =>
        [.. RawVarint((ulong)((field << 3) | 5)), .. BitConverter.GetBytes(value)];

    private static byte[] LengthDelimited(int field, byte[] payload) =>
        [.. RawVarint((ulong)((field << 3) | 2)), .. RawVarint((ulong)payload.Length), .. payload];

    private static byte[] RawVarint(ulong value)
    {
        var bytes = new List<byte>();
        while (value >= 0x80)
        {
            bytes.Add((byte)(value | 0x80));
            value >>= 7;
        }

        bytes.Add((byte)value);
        return [.. bytes];
    }
}
