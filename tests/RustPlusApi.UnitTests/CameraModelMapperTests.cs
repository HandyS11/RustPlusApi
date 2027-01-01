using RustPlusApi.Extensions;
using RustPlusContracts;
using Xunit;
using ProtoVector3 = RustPlusContracts.Vector3;

namespace RustPlusApi.UnitTests;

/// <summary>Covers the camera mappers' null/presence branches not hit by the broadcast fixture.</summary>
public class CameraModelMapperTests
{
    [Fact]
    public void ToVector3_Null_ReturnsZeroVector()
    {
        ProtoVector3? v = null;
        var result = v.ToVector3();
        Assert.Equal(0, result.X);
        Assert.Equal(0, result.Y);
        Assert.Equal(0, result.Z);
    }

    [Fact]
    public void ToCameraEntity_NameNotSent_IsNull()
    {
        // The server sends a player's name only within 10 m of the camera.
        var entity = new AppCameraRays.Entity
        {
            EntityId = 1, Type = AppCameraRays.EntityType.Player
        };

        Assert.Null(entity.ToCameraEntity().Name);
    }

    [Fact]
    public void ToCameraFrame_NullRayData_BecomesEmpty_AndNullVectorsStayNull()
    {
        var rays = new AppCameraRays
        {
            VerticalFov = 90f, SampleOffset = 1, Distance = 50f, RayData = null
        };

        var frame = rays.ToCameraFrame();

        Assert.Empty(frame.RayData);
        Assert.Null(frame.TimeOfDay);
        Assert.Null(frame.CameraPosition);
        Assert.Null(frame.CameraRotation);
        Assert.Null(frame.SampleRotation);
        Assert.Empty(frame.Entities);
        Assert.Null(frame.SampleCount);
        Assert.Null(frame.SampleJitter);
        Assert.Null(frame.JitterSeed);
    }

    [Fact]
    public void ToCameraFrame_WithTimeOfDayAndCameraVectors_MapsThem()
    {
        var rays = new AppCameraRays
        {
            VerticalFov = 90f,
            RayData = [1],
            TimeOfDay = 0.5f,
            CameraPosition = new ProtoVector3
            {
                X = 1, Y = 2, Z = 3
            },
            CameraRotation = new ProtoVector3
            {
                X = 4, Y = 5, Z = 6
            },
            SampleRotation = new ProtoVector3
            {
                X = 7, Y = 8, Z = 9
            }
        };

        var frame = rays.ToCameraFrame();

        Assert.Equal(0.5f, frame.TimeOfDay);
        Assert.Equal(1, frame.CameraPosition!.X);
        Assert.Equal(6, frame.CameraRotation!.Z);
        Assert.Equal(9, frame.SampleRotation!.Z);
    }

    [Fact]
    public void ToCameraRaysEvent_NullRayData_BecomesEmpty_AndNullVectorsStayNull()
    {
        var rays = new AppCameraRays
        {
            VerticalFov = 90f, SampleOffset = 1, Distance = 50f, RayData = null
        };

        var frame = rays.ToCameraRaysEvent();

        Assert.Empty(frame.RayData);
        Assert.Null(frame.TimeOfDay);
        Assert.Null(frame.CameraPosition);
        Assert.Null(frame.CameraRotation);
        Assert.Null(frame.SampleRotation);
        Assert.Null(frame.SampleCount);
        Assert.Null(frame.SampleJitter);
        Assert.Null(frame.JitterSeed);
    }

    [Fact]
    public void ToCameraRaysEvent_WithTimeOfDayAndCameraVectors_MapsThem()
    {
        var rays = new AppCameraRays
        {
            VerticalFov = 90f,
            RayData = [1],
            TimeOfDay = 0.75f,
            CameraPosition = new ProtoVector3
            {
                X = 10, Y = 20, Z = 30
            },
            CameraRotation = new ProtoVector3
            {
                X = 1, Y = 2, Z = 3
            },
            SampleRotation = new ProtoVector3
            {
                X = 4, Y = 5, Z = 6
            }
        };

        var frame = rays.ToCameraRaysEvent();

        Assert.Equal(0.75f, frame.TimeOfDay);
        Assert.Equal(10, frame.CameraPosition!.X);
        Assert.Equal(3, frame.CameraRotation!.Z);
        Assert.Equal(6, frame.SampleRotation!.Z);
    }

    [Fact]
    public void ToCameraFrame_WithSamplingFields_MapsThem()
    {
        // sample_count, sample_jitter and jitter_seed arrived in server build 27096015.
        var frame = SampledRays(0.5f).ToCameraFrame();

        Assert.Equal(3000, frame.SampleCount);
        Assert.Equal(0.5f, frame.SampleJitter);
        Assert.Equal(uint.MaxValue, frame.JitterSeed);
    }

    [Fact]
    public void ToCameraRaysEvent_WithSamplingFields_MapsThem()
    {
        var frame = SampledRays(0.5f).ToCameraRaysEvent();

        Assert.Equal(3000, frame.SampleCount);
        Assert.Equal(0.5f, frame.SampleJitter);
        Assert.Equal(uint.MaxValue, frame.JitterSeed);
    }

    [Fact]
    public void ToCameraFrame_JitterDisabled_ReportsZeroNotNull()
    {
        // The server's rayJitter convar set to 0 disables jitter and sends an explicit 0, which
        // must not collapse into "not reported".
        Assert.Equal(0f, SampledRays(0f).ToCameraFrame().SampleJitter);
        Assert.Equal(0f, SampledRays(0f).ToCameraRaysEvent().SampleJitter);
    }

    [Fact]
    public void ToCameraFrame_Time_IsMappedOnlyWhenReported()
    {
        // time arrived in server build 27502668; an older server does not send it.
        var rays = SampledRays(0.5f);
        Assert.Null(rays.ToCameraFrame().Time);
        Assert.Null(rays.ToCameraRaysEvent().Time);

        rays.Time = 86_400.125;

        Assert.Equal(86_400.125, rays.ToCameraFrame().Time);
        Assert.Equal(86_400.125, rays.ToCameraRaysEvent().Time);
    }

    private static AppCameraRays SampledRays(float sampleJitter) => new()
    {
        VerticalFov = 65f,
        RayData = [0],
        SampleCount = 3000,
        SampleJitter = sampleJitter,
        JitterSeed = uint.MaxValue
    };
}
