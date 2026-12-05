using RustPlusApi.Data.Cameras;

namespace RustPlusApi.Camera;

/// <summary>
/// Places points on a camera's image, to draw what the camera sees over a <see cref="CameraRenderer"/>
/// render: the players in <see cref="CameraFrame.Entities"/>, or the entities of a
/// <see cref="CameraView"/>. It inverts how the server casts each pixel's ray (its
/// <c>RaycastRaySetupJob</c>), so a projected point lands on the pixel whose ray hit it.
/// </summary>
/// <remarks>
/// Two frames of reference are involved. The <em>camera frame</em> is centred on the camera, in metres,
/// with x to the right, y up and z forward; <see cref="CameraEntity.Position"/> is already in it. The
/// <em>world</em> is the server's, where <see cref="CameraView"/> places its entities. A camera rotation
/// is Euler angles in radians, as <see cref="CameraFrame.CameraRotation"/> and
/// <see cref="CameraView.CameraRotation"/> carry it, applied like the game engine does: around z, then x,
/// then y.
/// </remarks>
public static class CameraProjection
{
    /// <summary>
    /// Projects a point in the camera frame onto the image.
    /// </summary>
    /// <param name="cameraPoint">The point in the camera frame (x right, y up, z forward, metres), such as
    /// a <see cref="CameraEntity.Position"/>.</param>
    /// <param name="verticalFov">The camera's vertical field of view in degrees, from
    /// <see cref="CameraFrame.VerticalFov"/> or <see cref="CameraView.VerticalFov"/>.</param>
    /// <param name="width">The image width in pixels, from <see cref="CameraInfo.Width"/>.</param>
    /// <param name="height">The image height in pixels, from <see cref="CameraInfo.Height"/>.</param>
    /// <param name="x">The image column, counted from the left edge. Whole numbers are pixel centres, so
    /// round it to get the pixel. It can fall outside the image.</param>
    /// <param name="y">The image row, counted down from the top edge, like the rows of a
    /// <see cref="CameraRenderer"/> render. Whole numbers are pixel centres. It can fall outside the
    /// image.</param>
    /// <returns><see langword="true"/> when the point is in front of the camera;
    /// <see langword="false"/>, with <paramref name="x"/> and <paramref name="y"/> set to
    /// <see cref="float.NaN"/>, when it is level with or behind it.</returns>
    public static bool TryProject(Vector3 cameraPoint,
        float verticalFov,
        int width,
        int height,
        out float x,
        out float y)
    {
        if (!(cameraPoint.Z > 0f))
        {
            x = float.NaN;
            y = float.NaN;
            return false;
        }

        // The server aims pixel p's ray at ((p - size / 2) / size) * worldHeight (times the aspect ratio
        // across), where worldHeight spans the field of view one metre in front of the camera.
        var worldHeight = 2d * Math.Tan(Math.PI / 360d * verticalFov);
        var across = cameraPoint.X / (cameraPoint.Z * worldHeight * width / height);
        var up = cameraPoint.Y / (cameraPoint.Z * worldHeight);
        x = (float)((across * width) + (width / 2d));

        // The server counts pixel rows up from the bottom of the view; image rows count down from the top.
        y = (float)(height - 1 - ((up * height) + (height / 2d)));
        return true;
    }

    /// <summary>
    /// Projects a world-space point, such as a <see cref="CameraViewEntity.Position"/>, onto the image of
    /// the camera that sent <paramref name="view"/>.
    /// </summary>
    /// <param name="worldPoint">The point in world space.</param>
    /// <param name="view">The view whose camera pose and field of view to project with.</param>
    /// <param name="width">The image width in pixels, from <see cref="CameraInfo.Width"/>.</param>
    /// <param name="height">The image height in pixels, from <see cref="CameraInfo.Height"/>.</param>
    /// <param name="x">The image column; see <see cref="TryProject"/>.</param>
    /// <param name="y">The image row; see <see cref="TryProject"/>.</param>
    /// <returns><see langword="true"/> when the point is in front of the camera.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="view"/> is <see langword="null"/>.</exception>
    public static bool TryProjectWorld(Vector3 worldPoint,
        CameraView view,
        int width,
        int height,
        out float x,
        out float y)
    {
#pragma warning disable CA1510 // ArgumentNullException.ThrowIfNull is not available on netstandard2.0
        if (view is null)
        {
            throw new ArgumentNullException(nameof(view));
        }
#pragma warning restore CA1510

        return TryProject(WorldToCamera(worldPoint, view.CameraPosition, view.CameraRotation), view.VerticalFov,
            width, height, out x, out y);
    }

    /// <summary>Converts a world-space point into the camera frame.</summary>
    /// <param name="worldPoint">The point in world space.</param>
    /// <param name="cameraPosition">The camera's world-space position.</param>
    /// <param name="cameraRotation">The camera's rotation, as Euler angles in radians.</param>
    /// <returns>The point in the camera frame (x right, y up, z forward, metres).</returns>
    public static Vector3 WorldToCamera(Vector3 worldPoint, Vector3 cameraPosition, Vector3 cameraRotation)
    {
        var r = Rotation(cameraRotation);
        var dx = (double)worldPoint.X - cameraPosition.X;
        var dy = (double)worldPoint.Y - cameraPosition.Y;
        var dz = (double)worldPoint.Z - cameraPosition.Z;

        // A rotation's inverse is its transpose.
        return new Vector3
        {
            X = (float)((r[0] * dx) + (r[3] * dy) + (r[6] * dz)),
            Y = (float)((r[1] * dx) + (r[4] * dy) + (r[7] * dz)),
            Z = (float)((r[2] * dx) + (r[5] * dy) + (r[8] * dz))
        };
    }

    /// <summary>Converts a point in the camera frame into world space.</summary>
    /// <param name="cameraPoint">The point in the camera frame (x right, y up, z forward, metres), such as a
    /// <see cref="CameraEntity.Position"/>.</param>
    /// <param name="cameraPosition">The camera's world-space position, such as
    /// <see cref="CameraFrame.CameraPosition"/>.</param>
    /// <param name="cameraRotation">The camera's rotation, as Euler angles in radians, such as
    /// <see cref="CameraFrame.CameraRotation"/>.</param>
    /// <returns>The point in world space.</returns>
    public static Vector3 CameraToWorld(Vector3 cameraPoint, Vector3 cameraPosition, Vector3 cameraRotation)
    {
        var r = Rotation(cameraRotation);
        double x = cameraPoint.X, y = cameraPoint.Y, z = cameraPoint.Z;
        return new Vector3
        {
            X = (float)(cameraPosition.X + (r[0] * x) + (r[1] * y) + (r[2] * z)),
            Y = (float)(cameraPosition.Y + (r[3] * x) + (r[4] * y) + (r[5] * z)),
            Z = (float)(cameraPosition.Z + (r[6] * x) + (r[7] * y) + (r[8] * z))
        };
    }

    /// <summary>
    /// The rotation matrix (row-major) of Euler angles applied around z, then x, then y: the product
    /// Ry · Rx · Rz, as the game engine builds a rotation from Euler angles.
    /// </summary>
    /// <param name="euler">The Euler angles, in radians.</param>
    private static double[] Rotation(Vector3 euler)
    {
        double cx = Math.Cos(euler.X), sx = Math.Sin(euler.X);
        double cy = Math.Cos(euler.Y), sy = Math.Sin(euler.Y);
        double cz = Math.Cos(euler.Z), sz = Math.Sin(euler.Z);
        return
        [
            (cy * cz) + (sy * sx * sz), (sy * sx * cz) - (cy * sz), sy * cx,
            cx * sz, cx * cz, -sx,
            (cy * sx * sz) - (sy * cz), (sy * sz) + (cy * sx * cz), cy * cx,
        ];
    }
}
