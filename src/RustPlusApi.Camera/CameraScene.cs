using System.Diagnostics.CodeAnalysis;
using RustPlusApi.Data.Cameras;

namespace RustPlusApi.Camera;

/// <summary>
/// The entities a camera currently sees, kept up to date from its <see cref="CameraView"/> stream (view
/// version 2, Rust+ premium). Feed every view to <see cref="Apply"/> in arrival order: a snapshot
/// replaces the whole set, and a delta adds, updates and removes entities.
/// <see cref="CameraController"/> keeps one for you in <see cref="CameraController.Scene"/>.
/// </summary>
/// <remarks>Thread-safe: the views usually arrive on the client's receive loop while the scene is read
/// elsewhere.</remarks>
public sealed class CameraScene
{
    private readonly Dictionary<ulong, CameraViewEntity> _entities = [];

#if NET10_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    /// <summary>
    /// Whether a full snapshot has been applied since the scene was created or cleared. Until then the
    /// scene holds only what deltas have shown, which may miss entities that have not changed since the
    /// camera started viewing. The server sends a snapshot when viewing starts and every 10 seconds.
    /// </summary>
    public bool HasSnapshot
    {
        get
        {
            lock (_gate)
            {
                return field;
            }
        }
        private set;
    }

    /// <summary>The most recently applied view, for the camera's pose, field of view and the hour; or
    /// <see langword="null"/> before the first.</summary>
    public CameraView? LatestView
    {
        get
        {
            lock (_gate)
            {
                return field;
            }
        }
        private set;
    }


    /// <summary>Applies a view: a snapshot replaces every entity, a delta adds, updates and removes
    /// them.</summary>
    /// <param name="view">The view, in the order the server sent it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="view"/> is <see langword="null"/>.</exception>
    public void Apply(CameraView view)
    {
#pragma warning disable CA1510 // ArgumentNullException.ThrowIfNull is not available on netstandard2.0
        if (view is null)
        {
            throw new ArgumentNullException(nameof(view));
        }
#pragma warning restore CA1510

        lock (_gate)
        {
            if (view.IsFullSnapshot)
            {
                _entities.Clear();
                HasSnapshot = true;
            }

            foreach (var id in view.RemovedEntityIds)
            {
                _entities.Remove(id);
            }

            foreach (var entity in view.Entities)
            {
                _entities[entity.EntityId] = entity;
            }

            LatestView = view;
        }
    }

    /// <summary>A copy of the entities in view, in no particular order. Later views do not change a copy
    /// already taken.</summary>
    [SuppressMessage("Major Code Smell", "S2365:Properties should not make collection or array copies",
        Justification = "A documented snapshot: the copy keeps callers from holding a live view that the "
                        + "receive loop mutates.")]
    public IReadOnlyList<CameraViewEntity> Entities
    {
        get
        {
            lock (_gate)
            {
                return [.. _entities.Values];
            }
        }
    }

    /// <summary>Looks up an entity in view by its identifier.</summary>
    /// <param name="entityId">The entity's <see cref="CameraViewEntity.EntityId"/>.</param>
    /// <param name="entity">The entity when it is in view; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the entity is in view.</returns>
    public bool TryGetEntity(ulong entityId, out CameraViewEntity? entity)
    {
        lock (_gate)
        {
            return _entities.TryGetValue(entityId, out entity);
        }
    }

    /// <summary>Forgets every entity and the latest view, as if no view had arrived. Call it when the
    /// camera changes or the connection drops: the server then starts again with a new snapshot, under
    /// new entity ids.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _entities.Clear();
            HasSnapshot = false;
            LatestView = null;
        }
    }
}
