using RustPlusApi.Data.Cameras;
using Xunit;

namespace RustPlusApi.Camera.UnitTests;

/// <summary>
/// Pins how <see cref="CameraScene"/> folds the view stream: a snapshot replaces the set, a delta
/// upserts and removes, and the reads are copies.
/// </summary>
public class CameraSceneTests
{
    private static CameraViewEntity Entity(ulong id, string? name = null) => new()
    {
        EntityId = id, PrefabId = (uint)id * 10, Name = name
    };

    private static CameraView Snapshot(params CameraViewEntity[] entities) => new()
    {
        IsFullSnapshot = true, Entities = entities
    };

    private static CameraView Delta(CameraViewEntity[] entities, params ulong[] removed) => new()
    {
        Entities = entities, RemovedEntityIds = removed
    };

    [Fact]
    public void NewScene_IsEmpty()
    {
        var scene = new CameraScene();

        Assert.Empty(scene.Entities);
        Assert.False(scene.HasSnapshot);
        Assert.Null(scene.LatestView);
        Assert.False(scene.TryGetEntity(1, out var entity));
        Assert.Null(entity);
    }

    [Fact]
    public void Apply_Snapshot_ReplacesEveryEntity()
    {
        var scene = new CameraScene();
        scene.Apply(Snapshot(Entity(1), Entity(2)));

        scene.Apply(Snapshot(Entity(3)));

        Assert.Equal([3UL], scene.Entities.Select(e => e.EntityId));
        Assert.True(scene.HasSnapshot);
    }

    [Fact]
    public void Apply_Delta_AddsUpdatesAndRemoves()
    {
        var scene = new CameraScene();
        scene.Apply(Snapshot(Entity(1), Entity(2, "old"), Entity(3)));

        scene.Apply(Delta([Entity(2, "new"), Entity(4)], 1));

        Assert.Equal([2UL, 3UL, 4UL], scene.Entities.Select(e => e.EntityId).Order());
        Assert.True(scene.TryGetEntity(2, out var updated));
        Assert.Equal("new", updated!.Name);
        Assert.False(scene.TryGetEntity(1, out _));
    }

    [Fact]
    public void Apply_DeltaBeforeAnySnapshot_IsKeptWithoutClaimingASnapshot()
    {
        var scene = new CameraScene();

        scene.Apply(Delta([Entity(5)]));

        Assert.Equal([5UL], scene.Entities.Select(e => e.EntityId));
        Assert.False(scene.HasSnapshot);
    }

    [Fact]
    public void Apply_RemovalOfAnUnknownEntity_IsIgnored()
    {
        var scene = new CameraScene();
        scene.Apply(Snapshot(Entity(1)));

        scene.Apply(Delta([], 99));

        Assert.Equal([1UL], scene.Entities.Select(e => e.EntityId));
    }

    [Fact]
    public void Apply_EntityRemovedAndReAddedInOneView_StaysInView()
    {
        // Removals apply before upserts, so a view that drops and re-sends an id keeps the new copy.
        var scene = new CameraScene();
        scene.Apply(Snapshot(Entity(1, "old")));

        scene.Apply(Delta([Entity(1, "new")], 1));

        Assert.True(scene.TryGetEntity(1, out var entity));
        Assert.Equal("new", entity!.Name);
    }

    [Fact]
    public void Apply_TracksTheLatestView()
    {
        var scene = new CameraScene();
        var first = Snapshot(Entity(1));
        var second = Delta([]) with
        {
            Hour = 13.5f, VerticalFov = 65f
        };

        scene.Apply(first);
        Assert.Same(first, scene.LatestView);

        scene.Apply(second);
        Assert.Same(second, scene.LatestView);
    }

    [Fact]
    public void Apply_NullView_Throws()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => new CameraScene().Apply(null!));

        Assert.Equal("view", ex.ParamName);
    }

    [Fact]
    public void Entities_IsACopy_ThatLaterViewsLeaveAlone()
    {
        var scene = new CameraScene();
        scene.Apply(Snapshot(Entity(1)));
        var taken = scene.Entities;

        scene.Apply(Snapshot(Entity(2), Entity(3)));

        Assert.Equal([1UL], taken.Select(e => e.EntityId));
    }

    [Fact]
    public void Clear_ForgetsEntitiesSnapshotAndLatestView()
    {
        var scene = new CameraScene();
        scene.Apply(Snapshot(Entity(1)));

        scene.Clear();

        Assert.Empty(scene.Entities);
        Assert.False(scene.HasSnapshot);
        Assert.Null(scene.LatestView);
    }

    [Fact]
    public async Task Apply_FromManyThreads_KeepsEveryEntity()
    {
        var scene = new CameraScene();

        await Task.WhenAll(Enumerable.Range(0, 8).Select(thread => Task.Run(() =>
        {
            for (var i = 0; i < 250; i++)
            {
                scene.Apply(Delta([Entity((ulong)((thread * 1000) + i))]));
                _ = scene.Entities.Count;
            }
        })));

        Assert.Equal(2000, scene.Entities.Count);
    }
}
