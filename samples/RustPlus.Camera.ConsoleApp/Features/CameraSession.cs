using RustPlus.Camera.ConsoleApp.Utils;
using RustPlus.ConsoleApp.Utils;
using RustPlusApi.Camera;
using RustPlusApi.Data.Cameras;
using RustPlusApi.Data.Events;
using RustPlusApi.Interfaces;

namespace RustPlus.Camera.ConsoleApp.Features;

internal sealed class CameraSession(IRustPlus rustPlus, EntityIdStore ids)
{
    /// <summary>How far one mouse-look keypress turns the camera, in mouse-delta units.</summary>
    private const float LookStep = 10f;

    /// <summary>How many scene entities the in-view listing prints before summarising the rest.</summary>
    private const int ListedEntities = 15;

    /// <summary>Asks for the entity view (Rust+ premium) on top of the rays. A server that does not
    /// grant it answers with view version 1 instead of an error, so it is safe to always ask.</summary>
    private static readonly CameraSubscribeOptions Options = new()
    {
        ViewVersion = CameraViewVersion.Entities
    };

    public async Task RunAsync()
    {
        Console.Clear();
        Console.WriteLine("Camera.");
        var cameraId = ids.GetString("cameraId");

        var response = await CameraController.SubscribeAsync(rustPlus, cameraId, Options);
        if (!response.IsSuccess)
        {
            DisplayUtilities.DisplayJson("SubscribeToCamera", response);
            return;
        }

        await using var controller = response.Data!;
        var renderer = new CameraRenderer(controller.Info.Width, controller.Info.Height);
        var renderLock = new object();
        var skippedFrames = 0;
        CameraRaysEventArg? latestFrame = null;

        controller.OnFrameReceived += OnRays;

        void OnRays(object? _, CameraRaysEventArg frame)
        {
            lock (renderLock)
            {
                latestFrame = frame;
                try
                {
                    renderer.AddRays(frame);
                }
                catch (InvalidDataException)
                {
                    // Never let a bad frame escape the handler: it would surface on the client's
                    // ErrorOccurred and pause the receive loop. The image just keeps its last state.
                    skippedFrames++;
                }
            }
        }

        try
        {
            var running = true;
            while (running)
            {
                Console.Clear();
                var flags = controller.Info.ControlFlags;
                Console.WriteLine(
                    $"Camera '{cameraId}' ({controller.Info.Width}x{controller.Info.Height}) — subscribed.");
                var deviceKind = "";
                if (controller.IsAutoTurret)
                {
                    deviceKind = " — auto-turret";
                }
                else if (controller.IsDrone)
                {
                    deviceKind = " — drone";
                }
                else if (controller.IsPtzCamera)
                {
                    deviceKind = " — PTZ camera";
                }

                Console.WriteLine(
                    $"Supported controls: {(flags == CameraControlFlags.None ? "none (static camera)" : flags)}{deviceKind}");
                Console.WriteLine(controller.HasEntityView
                    ? $"View version {controller.Info.Version}: rays plus the entities in view."
                    : $"View version {controller.Info.Version ?? 1}: rays only (the entity view needs Rust+ premium).");
                lock (renderLock)
                {
                    if (skippedFrames > 0)
                    {
                        Console.WriteLine($"Skipped {skippedFrames} frame(s) whose ray data could not be decoded.");
                    }
                }

                // The menu only lists actions this device advertises; the controller refuses
                // anything else client-side (NotSupported) without sending — the server would
                // ack unsupported inputs with success while silently ignoring them.
                Console.WriteLine("  p       : render an ASCII preview now");
                Console.WriteLine("  o       : save the current frame as a PNG (plus one with what is in view marked)");
                Console.WriteLine("  v       : list what is in view");
                if (flags.HasFlag(CameraControlFlags.Movement))
                {
                    Console.WriteLine("  w/a/s/d : move (forward/left/back/right, held ~0.5 s)");
                }

                if (flags.HasFlag(CameraControlFlags.Mouse))
                {
                    Console.WriteLine("  i/j/k/l : look (up/left/down/right)");
                }

                if (flags.HasFlag(CameraControlFlags.SprintAndDuck))
                {
                    Console.WriteLine("  space   : ascend (held ~0.5 s)");
                    Console.WriteLine("  c       : descend (held ~0.5 s)");
                }

                if (controller.IsPtzCamera)
                {
                    Console.WriteLine("  z       : zoom (cycles the zoom levels)");
                }

                if (controller.IsAutoTurret)
                {
                    Console.WriteLine("  f/g/h   : fire primary/secondary/third (press+release)");
                    Console.WriteLine("  r       : reload (press+release)");
                }

                Console.WriteLine("  e       : use / interact");
                Console.WriteLine("  u       : unsubscribe and go back");
                Console.Write("\nPress a key: ");

                var key = char.ToLowerInvariant(Console.ReadKey(intercept: true).KeyChar);
                Console.WriteLine();

                switch (key)
                {
                    case 'p':
                        byte[] asciiFrame;
                        lock (renderLock)
                        {
                            asciiFrame = renderer.Render();
                        }

                        CameraAsciiRenderer.Print(asciiFrame);
                        Console.WriteLine("\nPress any key to continue...");
                        Console.ReadKey(intercept: true);
                        break;
                    case 'o':
                        byte[] pngFrame;
                        lock (renderLock)
                        {
                            pngFrame = renderer.Render();
                        }

                        var path = SavePng(cameraId, "", pngFrame);
                        Console.WriteLine($"Saved {path}");
                        CameraRaysEventArg? markedFrame;
                        lock (renderLock)
                        {
                            markedFrame = latestFrame;
                        }

                        var overlay = CameraOverlay.Draw(pngFrame, markedFrame, controller.Scene.LatestView,
                            controller.Scene.Entities, out var marked);
                        if (marked > 0)
                        {
                            Console.WriteLine($"Saved {SavePng(cameraId, "_marked", overlay)} ({marked} marked)");
                        }

                        Console.WriteLine("\nPress any key to continue...");
                        Console.ReadKey(intercept: true);
                        break;
                    case 'v':
                        CameraRaysEventArg? listedFrame;
                        lock (renderLock)
                        {
                            listedFrame = latestFrame;
                        }

                        PrintInView(listedFrame, controller);
                        Console.WriteLine("\nPress any key to continue...");
                        Console.ReadKey(intercept: true);
                        break;
                    case 'w':
                        DisplayUtilities.DisplayJson("Move(Forward)",
                            await controller.MoveAsync(CameraButtons.Forward));
                        break;
                    case 'a':
                        DisplayUtilities.DisplayJson("Move(Left)", await controller.MoveAsync(CameraButtons.Left));
                        break;
                    case 's':
                        DisplayUtilities.DisplayJson("Move(Backward)",
                            await controller.MoveAsync(CameraButtons.Backward));
                        break;
                    case 'd':
                        DisplayUtilities.DisplayJson("Move(Right)", await controller.MoveAsync(CameraButtons.Right));
                        break;
                    case 'i':
                        DisplayUtilities.DisplayJson("Look(up)", await controller.LookAsync(0, -LookStep));
                        break;
                    case 'j':
                        DisplayUtilities.DisplayJson("Look(left)", await controller.LookAsync(-LookStep, 0));
                        break;
                    case 'k':
                        DisplayUtilities.DisplayJson("Look(down)", await controller.LookAsync(0, LookStep));
                        break;
                    case 'l':
                        DisplayUtilities.DisplayJson("Look(right)", await controller.LookAsync(LookStep, 0));
                        break;
                    case ' ':
                        // Sprint is the drone's ascend control (the SprintAndDuck flag).
                        DisplayUtilities.DisplayJson("Move(ascend)", await controller.MoveAsync(CameraButtons.Sprint));
                        break;
                    case 'c':
                        DisplayUtilities.DisplayJson("Move(descend)", await controller.MoveAsync(CameraButtons.Duck));
                        break;
                    case 'e':
                        DisplayUtilities.DisplayJson("Use", await controller.PressAsync(CameraButtons.Use));
                        break;
                    case 'z':
                        DisplayUtilities.DisplayJson("Zoom", await controller.ZoomAsync());
                        break;
                    case 'f':
                        DisplayUtilities.DisplayJson("Shoot", await controller.ShootAsync());
                        break;
                    case 'g':
                        DisplayUtilities.DisplayJson("FireSecondary",
                            await controller.PressAsync(CameraButtons.FireSecondary));
                        break;
                    case 'h':
                        DisplayUtilities.DisplayJson("FireThird", await controller.PressAsync(CameraButtons.FireThird));
                        break;
                    case 'r':
                        DisplayUtilities.DisplayJson("Reload", await controller.ReloadAsync());
                        break;
                    case 'u':
                        running = false;
                        break;
                }
            }
        }
        finally
        {
            controller.OnFrameReceived -= OnRays;
        }

        Console.WriteLine("Unsubscribed.");
    }

    /// <summary>Prints the players the latest ray frame lists and, with the entity view, the
    /// camera's scene.</summary>
    /// <param name="frame">The latest ray frame, or <see langword="null"/> before the first.</param>
    /// <param name="controller">The session whose scene to print.</param>
    private static void PrintInView(CameraFrame? frame, CameraController controller)
    {
        // Ray frames list players up to 30 m away, in the camera frame, and name them within 10 m.
        var players = frame?.Entities.ToList() ?? [];
        Console.WriteLine($"Players in the latest frame: {players.Count}");
        foreach (var player in players)
        {
            var p = player.Position;
            var distance = MathF.Sqrt((p.X * p.X) + (p.Y * p.Y) + (p.Z * p.Z));
            Console.WriteLine(
                $"  {player.Name ?? "(unnamed beyond 10 m)",-24} {distance,6:0.0} m  at ({p.X:0.0}, {p.Y:0.0}, {p.Z:0.0})");
        }

        if (!controller.HasEntityView)
        {
            Console.WriteLine("No entity view: the server granted rays only.");
            return;
        }

        var scene = controller.Scene;
        var entities = scene.Entities;
        var view = scene.LatestView;
        Console.WriteLine(
            $"Entities in the scene: {entities.Count}{(scene.HasSnapshot ? "" : " (no full snapshot yet)")}"
            + (view is null ? "" : $", hour {view.Hour:0.0}"));
        foreach (var entity in entities.OrderBy(e => Distance(e, view)).Take(ListedEntities))
        {
            var kind = entity.Player is null ? $"prefab {entity.PrefabId}" : $"player {entity.Name}";
            Console.WriteLine($"  #{entity.EntityId,-20} {kind,-28} {Distance(entity, view),6:0.0} m");
        }

        if (entities.Count > ListedEntities)
        {
            Console.WriteLine($"  … and {entities.Count - ListedEntities} more.");
        }
    }

    private static float Distance(CameraViewEntity entity, CameraView? view)
    {
        if (view is null)
        {
            return float.NaN;
        }

        var dx = entity.Position.X - view.CameraPosition.X;
        var dy = entity.Position.Y - view.CameraPosition.Y;
        var dz = entity.Position.Z - view.CameraPosition.Z;
        return MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }

    private static string SavePng(string cameraId, string suffix, byte[] pngBytes)
    {
        var safeId = string.Join("_", cameraId.Split(Path.GetInvalidFileNameChars()));
        var path = Path.GetFullPath($"camera_{safeId}_{DateTime.Now:yyyyMMdd_HHmmss}{suffix}.png");
        File.WriteAllBytes(path, pngBytes);
        return path;
    }
}
