# Credentials

To use Rust+ you need credentials. There are two kinds:

- **FCM credentials** — identify your "device" to Google Firebase Cloud Messaging so you can
  receive Rust+ push notifications (used by `RustPlusFcm`).
- **Server pairing values** — `ip`, `port`, `playerId`, `playerToken` for a specific server, sent
  to you as a push notification when you choose *Pair with Server* in game (used by `RustPlus`).

The `RustPlusApi.Fcm.Registration` package acquires both natively, replacing the
`rustplus.js` Node CLI.

The quickest route is the console sample, `RustPlus.Register.ConsoleApp`: run it once, sign in to
Steam in the browser window it opens, and pair in game. Everything below documents the registration
chain it drives, which you can also call from your own code.

## The flow

```mermaid
sequenceDiagram
    participant App as Your app
    participant G as Google (GCM/Firebase/FCM)
    participant E as Expo
    participant St as Steam (your browser)
    participant FP as Facepunch (Rust Companion)
    participant Game as Rust (in game)

    App->>G: 1. GCM check-in
    G-->>App: androidId + securityToken
    App->>G: 2-3. Firebase install + FCM register
    G-->>App: FCM token
    App->>E: 4. Expo push token
    E-->>App: ExponentPushToken[...]
    App->>St: 5. Steam login in a browser the library drives (captures Facepunch's rust-plus redirect)
    St-->>App: Steam auth token + Steam64 id, read from that redirect
    App->>FP: 6. Register device with Rust Companion
    FP-->>App: subscribed to pairing pushes
    Note over App: 7. CredentialsStore.Save("rustplus.config.json")
    Game->>FP: 8. "Pair with Server" in game
    FP->>G: push notification
    G-->>App: ServerPairing (ip/port/playerId/playerToken/serverId)
```

`FcmRegistration` orchestrates the whole chain:

```csharp
using RustPlusApi.Fcm.Registration;

var registration = new FcmRegistration();

// Steps 1–4: GCM check-in → Firebase install → FCM register → Expo token.
var credentials = await registration.AcquireCredentialsAsync();

// Steps 5–6: interactive Steam login (opens a browser window the library drives) + Rust Companion device registration.
var steamLogin = await registration.RegisterWithRustPlusAsync(
    credentials,
    onLoginUrl: url => Console.WriteLine($"Steam login address: {url}"));

// Step 7: persist for later runs.
CredentialsStore.Save("rustplus.config.json", credentials);

// Step 8: pair in game; one await yields the RustPlus constructor args.
using var listener = new PairingListener(credentials);
ServerPairing pairing = await listener.WaitForServerPairingAsync();
// new RustPlus(new CompanionConnection(pairing.ServerId, steamLogin.Token, pairing.PlayerId, pairing.PlayerToken))
// or, where the server still accepts direct connections:
// new RustPlus(new DirectConnection(pairing.Ip, pairing.Port, pairing.PlayerId, pairing.PlayerToken))
```

| Step | Component | Result |
| --- | --- | --- |
| 1 | `AndroidFcmRegister.CheckInAsync` | Android id + security token |
| 2 | `AndroidFcmRegister.InstallAsync` | Firebase installation token |
| 3 | `AndroidFcmRegister.RegisterFcmAsync` | FCM token |
| 4 | `ExpoPushClient.GetTokenAsync` | Expo push token |
| 5 | `SteamLoginService.LoginAsync` | Steam auth token + Steam64 id (`SteamLoginResult`) |
| 6 | `RustCompanionClient.RegisterAsync` | device subscribed to pairing pushes |
| 7 | `CredentialsStore.Save` | `rustplus.config.json` |
| 8 | `PairingListener` | `ServerPairing` (ip/port/playerId/playerToken/serverId) |

Steps 1–7 run once. Step 8 happens every time you pair a new server in game.

The Steam auth token from step 5 (`SteamLoginResult.Token`) is also the `AuthToken` that the
[companion socket](rustplus-client.md#companion-socket) authenticates with, alongside the pairing's
`ServerId`. `CredentialsStore` does not save it — keep it yourself if you connect that way.

## How the Steam login works

`SteamLoginService` opens a browser window of its own and drives it over the Chrome DevTools
Protocol (CDP). It does not listen for a redirect: Facepunch now ends the login by redirecting to
the Rust+ app's own address, `rust-plus://rust-auth-session?…`, which no ordinary web page can
receive, so the library captures that redirect inside the browser instead.

> [!NOTE]
> Before Facepunch's October 2026 change, this section described a loopback `returnUrl` and an
> `HttpListener`. Facepunch no longer redirects there, and that route is gone from the library.

1. **Find a browser.** Edge on Windows first, otherwise Chrome, Brave or Chromium, including
   Flatpak. Snap browsers are detected and skipped (so is a launcher script that starts one, such as
   Ubuntu's apt `chromium-browser`), and relative `PATH` entries are ignored.
   `SteamLoginOptions.BrowserPath` (an absolute path) overrides the search.
2. **Start it with a fresh temporary profile** and a DevTools debugging port the browser picks
   itself (it reports the port in a `DevToolsActivePort` file in the profile). You sign in to Steam
   in that window, so you are not signed in there already. The profile lives in
   `<temp>/RustPlusApi.SteamLogin/<random>` on Windows and macOS,
   `$XDG_CACHE_HOME/RustPlusApi.SteamLogin/<random>` (or `~/.cache/…`) on Linux, and
   `~/.var/app/<app-id>/cache/RustPlusApi.SteamLogin/<random>` for a Flatpak browser.
3. **Open the login page**, `https://companion-rust.facepunch.com/login?returnUrl=%2Fapp%3FreturnUrl%3Drust-plus%3A%2F%2Frust-auth-session`,
   and watch only Facepunch's `/app` and `/login-failed` pages. On the `/app` steps the browser is
   reported as Android Chrome (see [Desktop browsers](#desktop-browsers)). Nothing is injected into
   the page and nothing is clicked.
4. **Capture the redirect.** When Facepunch answers with `rust-plus://rust-auth-session?…`, the
   library reads the Steam id and token from it and never follows it, so the official Rust+ desktop
   app is not launched.
5. **Clean up.** The browser is closed and the profile deleted after every login. If deletion
   fails, the login still succeeds and the next login sweeps the leftover; a leftover with no
   lock is swept after 5 minutes. A process killed hard (debugger stop, `kill`) can leave the
   browser window open for you to close.

`onLoginUrl` is called with the login URL first. The Rust+ auth token lives 14 days.

### Desktop browsers

Since December 2026, Facepunch's last step hands the token only to a browser whose user agent names
Android or iOS. Every desktop browser (Windows, Linux or macOS) gets a page that sends it on to the
Rust+ website instead, and nothing comes back. The library therefore reports its browser to
Facepunch as Android Chrome, on the `/app` steps only: it rewrites the `User-Agent`,
`Sec-CH-UA-Platform` and `Sec-CH-UA-Mobile` headers of those requests and nothing else. This is a
workaround for behaviour Facepunch controls, so it may break again.

Before December 2026, Facepunch refused only Windows browsers, with a "Login Failed" page, and the
library reported them as Linux. That is why 2.0.0-beta.10 and beta.11 now fail on every desktop.

### When there is no browser to drive

With Firefox only, only Snap browsers, no display (containers, SSH), or a browser that fails to
start, the login falls back to asking you for the address by hand. Set
`FcmRegistration.SteamLoginOptions.ReadPastedAddress`:

```csharp
var registration = new FcmRegistration
{
    SteamLoginOptions = new SteamLoginOptions
    {
        ReadPastedAddress = async (reason, ct) =>
        {
            Console.WriteLine(reason);                           // why the browser route was not used
            Console.WriteLine(SteamLoginService.PasteInstructions);
            Console.Write("Paste the address here: ");
            return await ReadLineAsync(ct) ?? "";                // your own cancellable line reader
        },
    },
};
```

The callback returns the `rust-plus://rust-auth-session?…` address the user copies from their own
browser's developer tools. Nothing calls back to your application: Facepunch only follows its own
return addresses, so the address has to be carried over by hand. `PasteInstructions` tells the user
how, in Chrome or Edge:

1. Open the developer tools (F12) and, in the **Network** panel, tick **Keep log** (**Preserve
   log** in older versions).
2. Make the browser report a phone, because Facepunch hands the token only to phones: open
   **Network conditions** (the icon next to the throttling menu), untick **Use browser default**
   under **User agent**, and pick the **Chrome — Android Mobile** preset. The device toolbar
   (Ctrl+Shift+M) with a phone selected works too.
3. Open the login address and sign in to Steam **once**. When it works, nothing visible happens:
   the browser cannot open `rust-plus://`, so it stays where it is. Signing in again only starts a
   new login.
4. In the Network panel, right-click the failed request named `rust-auth-session?steamId=…` and
   choose **Copy → Copy URL**. That is the address. (It is also the `Location` response header of
   the request named `app?returnUrl=rust-plus://rust-auth-session` just before it.)

Surrounding whitespace, quotes and a leading `Location:` label are tolerated. Without the callback, `LoginAsync` throws
`InvalidOperationException` with the message `{reason} {PasteInstructions} Login address: {loginUrl}`.

### Failures

- **"The browser window was closed before the Steam login finished."** You closed the window early.
- **"Facepunch refused the Steam login at its last step (it answered with a page instead of the
  sign-in redirect). Facepunch may have changed its login."** Facepunch answered its final `/app`
  step with a page instead of the redirect; the window closes at once, so you may only glimpse it.
  That is the desktop block above. If the message adds "although the browser was reported as
  Android", the workaround no longer gets past Facepunch's check.
- **"Facepunch showed its Login Failed page (reason: …). Start the login again."** Facepunch sent
  the browser to its Login Failed page. With `reason: cancelled` the login did not complete; start
  it again from the beginning.
- **"Facepunch answered HTTP … at its last step."** Facepunch's final `/app` step failed with that
  HTTP status; try again later.
- **"The browser rejected a debugging command during the Steam login."** The browser refused a CDP
  command; try another browser, or set `SteamLoginOptions.BrowserPath`.

### Security

While the login runs, the browser's DevTools debugging port listens on `127.0.0.1` without
authentication, so any local process could attach to the login window during that time. This is an
accepted local risk, as it was in the pre-September-2026 version of this login. The browser picks
the port itself as it starts, and the library reads it from the `DevToolsActivePort` file the
browser writes into the private profile directory, so no other process can take the port before the
browser binds it.

`port` (`SteamLoginService(port)`, `FcmRegistration(steamLoginPort: …)`) is kept for source
compatibility and is unused.

## Upstream fragility

Every network step depends on live Google, Expo and Facepunch services, whose endpoints and
constants drift when those apps change. The flow is ported from rustplus.js /
`@liamcottle/push-receiver`; if registration breaks, re-check `RegistrationConstants` against
those upstream sources. The offline test suite covers the deterministic parts; the live flow is
validated by running the `RustPlus.Register.ConsoleApp` sample end to end.

The Steam login is the most exposed of these. Facepunch has already changed it twice. In October
2026 it stopped honouring ordinary `returnUrl` redirects and began ending the login with a
`rust-plus://` redirect meant for its own app. In December 2026 it began sending that redirect to
phone browsers only. `SteamLoginService` depends on that redirect and on the Android workaround
staying valid. If Facepunch changes either again, expect "Facepunch refused the Steam login at its
last step…".

## Loading credentials back

```csharp
var credentials = CredentialsStore.Load("rustplus.config.json");
var listener = new RustPlusFcm(credentials);
```

The legacy rustplus.js `rustplus.config.json` format is also accepted by the FCM sample's loader.

> [!WARNING]
> `rustplus.config.json` contains long-lived push credentials (the GCM security token and
> FCM/Expo tokens) in plain JSON — anyone who can read the file can receive your pairing
> notifications. Treat it like a password file: keep it out of version control and shared
> directories. On .NET 10+ on Linux/macOS, `CredentialsStore.Save` restricts it to owner
> read/write; on other targets, restrict permissions yourself.
