# Samples

The repository ships four runnable console apps under [`samples/`](https://github.com/HandyS11/RustPlusApi/tree/develop/samples)
that fit together as one flow:

```mermaid
flowchart LR
    Reg["RustPlus.Register.ConsoleApp<br/>(one-time setup)"] --> Cfg["rustplus.config.json<br/>+ RustPlus(...) args"]
    Cfg --> Fcm["RustPlus.Fcm.ConsoleApp<br/>(listen for pairing / alarms)"]
    Cfg --> App["RustPlus.ConsoleApp<br/>(query / control the server)"]
    Cfg --> Cam["RustPlus.Camera.ConsoleApp<br/>(watch & control cameras)"]
```

> [!IMPORTANT]
> Credentials are never committed. The query, camera and listener apps ship a placeholder
> template (`credentials.sample.json` / `RustPlus.Fcm.ConsoleApp/sample-config.json`); you
> create the real `credentials.json` / `rustplus.config.json` locally — both are gitignored. The Register app needs no template, it
> generates `rustplus.config.json` for you.

## RustPlus.Register.ConsoleApp — get your credentials (start here)

The native, C#-only replacement for `npx @liamcottle/rustplus.js fcm-register`. It performs the
GCM/Firebase/FCM/Expo registration, opens a **browser window it drives itself** for the Steam login, registers with
Rust Companion, writes `rustplus.config.json`, then waits for you to pair in game.

```bash
dotnet run --project samples/RustPlus.Register.ConsoleApp
```

- Sign in to Steam in the window that opens: Edge on Windows, otherwise Chrome, Brave or Chromium
  (Flatpak included), with a fresh temporary profile that is deleted afterwards.
- With Firefox only, a Snap browser, or no display (containers, SSH), the sample prints why and how
  to get the login address by hand, and asks you to paste it.
- After the Steam login, open Rust → join your server → **Pair with Server**.
- It prints the absolute path of the saved `rustplus.config.json` and the
  connection to use with the other samples — through Facepunch's companion socket (`ServerId` +
  `AuthToken`) and directly — plus a ready-to-copy `credentials.json` for the query and camera apps.

## RustPlus.Fcm.ConsoleApp — listen for notifications

Listens for pairing/alarm notifications using the credentials from the register app.

```bash
# Copy the config produced by the Register app next to this project, then:
dotnet run --project samples/RustPlus.Fcm.ConsoleApp
# or pass the path explicitly:
dotnet run --project samples/RustPlus.Fcm.ConsoleApp -- /path/to/rustplus.config.json
```

It reads `rustplus.config.json` (the native format) and also accepts the legacy `rustplus.js`
config layout as a fallback — see [Troubleshooting](troubleshooting.md) if notifications don't
arrive.

## RustPlus.ConsoleApp — query and control a server

Interactive menu covering the full `IRustPlus` surface:

| Menu | What it exercises |
| --- | --- |
| **Common** | Server info, map (saved to `map.jpg`), map markers, time, Nexus auth. |
| **Team** | Team info, team chat, promote to leader, send message. |
| **Clan** | Clan info, clan chat, send message, set MOTD. |
| **Electricity** | Alarms, subscriptions, storage monitors, smart switches (get/set/strobe/toggle). |
| **Live Events** | Stream smart-switch, storage-monitor, team/clan chat and clan-change events live. |

Entity ids (alarm / smart switch / storage monitor) are remembered for the session — press
Enter at a prompt to reuse the last value.

```bash
# Copy the credentials.json printed by the Register app (or fill in credentials.sample.json:
# playerId / playerToken, plus serverId / authToken for the companion socket or ip / port to
# connect directly; ip / port may be empty when the pairing only offers the companion socket), then:
dotnet run --project samples/RustPlus.ConsoleApp
# or pass the path explicitly:
dotnet run --project samples/RustPlus.ConsoleApp -- /path/to/credentials.json
```

## RustPlus.Camera.ConsoleApp — watch and control cameras

Dedicated camera sample built on the [RustPlusApi.Camera](cameras.md) package. The interactive
mode prompts for a camera identifier and opens a managed `CameraController` session: live
ASCII preview, PNG save, movement & mouse look, PTZ zoom, turret shoot/reload
(press+release) — with the device kind detected and shown (static / PTZ / turret / drone).
Renders the camera protocol of Rust server build 27096015 and later.

It asks for the [entity view](cameras.md#the-entity-view-view-version-2-rust-premium) and shows
the view version the server granted. Without Rust+ premium that is version 1, and the session works
as before. `v` lists what is in view: the players the latest frame lists and, with the entity view,
the scene's entities by distance. `o` saves the render and, when something is in view, a second
PNG with each player boxed and each scene entity marked
([`CameraProjection`](cameras.md#marking-what-the-camera-sees)).

```bash
dotnet run --project samples/RustPlus.Camera.ConsoleApp
```

It also has a headless capture mode for recording a live camera. It writes a JSON dump of the
frames, which is what golden-test fixtures are made from. Each frame carries its offset, sample
count, jitter, camera pose and the players it lists, plus its ray data. The rendered PNG comes
with it. When players or entities were in view it also writes `<camera>-marked.png`, and with
the entity view the views go to `<camera>-views.json`. Player names are replaced with `"Player"`,
so a capture can be committed as a fixture:

```bash
dotnet run --project samples/RustPlus.Camera.ConsoleApp -- [credentialsPath] capture <cameraId> <durationSeconds> [outputDir]
```

## Where the apps look for config

By default each app reads its config from its **build output directory**; the `.csproj` copies a
`credentials.json` / `rustplus.config.json` placed next to the project into the output on build.
The simplest workflow is: put the file in the project folder and `dotnet run`. You can always
override the location by passing the path as the first argument.
