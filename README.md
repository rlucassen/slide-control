# Slide Control

A self-hosted web UI for [ROBBshop](https://www.robbshop.nl/) "Slide" curtain motors
(made by Innovation in Motion), written in C#/.NET so it's easy to maintain myself.
Runs as a single Docker container, talks directly to your Slide devices over their
local HTTP API — no cloud account involved.

## Reason

The original Slide webapp doesn't work very well, connecting to the network works, but 
actually calibrating and setting it up doesn't work for me. So I setup a local docker 
container to do calibrations and config changes since re-calibration is often needed for 
this device.

## Features

- Open / close / stop, precise position control (0–100%)
- Touch-Go on/off
- Calibration
- Motor strength tuning (max current / calibration current), capped at 1500/1450 —
  see `SlideMotorConfig` — since Slide/Innovation in Motion has never published a
  rated max and exceeding it risks straining or overheating the motor
- Wi-Fi reconfiguration (advanced, guarded behind a warning)
- Raw device status viewer (GetInfo, GetFirmware, Get.Location) and a redacted full
  device config viewer (Config.Get), so anything the API returns that isn't
  specifically surfaced in the UI is still visible
- Network scan to find Slide devices on your LAN, or add one manually by IP
- Device codes are persisted (SQLite) and encrypted at rest
- Live-updating dashboard (background polling pushes state to the UI automatically)

## Before you start: enable the local API on each Slide

The local API is off by default. With the device connected to Wi-Fi, double-press its
reset button — the LED should blink 5 times fast (local API on). Two blinks means
it's off. The 8-character device code you'll need to pair it here is printed on a
sticker on top of the unit.

## Building and deploying

This folder (`slide-control`, i.e. `/share/Public/Work/slide-control` on the NAS) is
the **source** — it builds the image, it doesn't run it. Deployment is split out to
`/docker/slide-control` on the private registry pattern documented in
`/docker/registry/README.md`:

```sh
./build-and-push.sh          # builds registry.internal/slide-control:latest and pushes it
# or: ./build-and-push.sh v2 # push a specific tag instead of overwriting latest
```

Then on the host that runs it:

```sh
cd /docker/slide-control
docker pull registry.internal/slide-control:latest
docker compose up -d
```

See `/docker/slide-control/README.md` for the actual runtime configuration (port,
polling interval, web UI auth) — this README only covers the app itself.

### Why `network_mode: host`

The Slide local API doesn't support mDNS/zeroconf — the only way to find a device is
to probe IP addresses directly. For that to find anything real, the container needs
to be on the real LAN subnet, not Docker's isolated bridge network, so the deployment
compose file uses `network_mode: host`. Supported by Synology/QNAP Container Manager
and by Docker on Linux, **not** by Docker Desktop on Mac/Windows.

Network scanning is entirely optional — **Add device** always works by typing in a
device's IP and code directly, whether or not scanning works on your setup.

### Data persistence

Everything that needs to survive a restart — paired devices, their (encrypted)
device codes, and the encryption key ring — lives under `/docker/slide-control/data`
on the runtime host, bind-mounted into the container at `/data`.

## Architecture

```
SlideControl.slnx
src/
  SlideControl.Web/            Blazor Server UI (Interactive Server render mode)
  SlideControl.Core/           Domain models, Slide HTTP client + digest auth, network scanner, background poller
  SlideControl.Infrastructure/ EF Core (SQLite) persistence, device-code encryption
tests/
  SlideControl.Tests/          xUnit — digest auth, Slide client request shapes, repository round-trips, CIDR math
```

- **Blazor Server** for the UI: pure C#, no JavaScript to maintain, and its SignalR
  circuit gives live-updating device cards for free. If you put a reverse proxy in
  front of this later, make sure it allows WebSocket upgrades.
- **SQLite via EF Core** for persistence — one file, no extra container.
- **ASP.NET Core Data Protection** encrypts device codes before they're written to
  disk; its key ring lives in `/data/keys` alongside the database so decryption keeps
  working across restarts and image updates.
- **Digest auth is hand-rolled** (`SlideControl.Core.Http.DigestAuthHandler`) rather
  than relying solely on `HttpClientHandler.Credentials`, since embedded-device
  digest implementations are often slightly off-spec — see the class's doc comment.

## Slide's local HTTP API

There's no official public documentation yet (Innovation in Motion hasn't published
it) — the protocol below comes from several open-source integrations that have
reverse-engineered it: [goslide-api](https://github.com/ualex73/goslide-api),
[node-red-contrib-slide](https://github.com/gvdhoven/node-red-contrib-slide), and
[this write-up](https://vdbrink.github.io/projects/slide_smart_curtains) — plus a
few endpoints below found directly against real hardware (see note under the table).

- Plain HTTP, port 80, JSON bodies, all calls are `POST`.
- Auth: HTTP Digest, username `user`, password = the device code — except some
  firmware answers `GetInfo` (and the undocumented `Get.*` endpoints below) without
  ever challenging for it. Don't rely on either behavior; the app handles both.

| Endpoint | Body | Purpose |
|---|---|---|
| `/rpc/Slide.GetInfo` | — | Full status |
| `/rpc/Slide.SetPos` | `{"pos": 0.0-1.0}` | Move (0 = open, 1 = closed) |
| `/rpc/Slide.Stop` | — | Stop mid-motion |
| `/rpc/Slide.Calibrate` | — | Run calibration |
| `/rpc/Slide.TouchGo` | `{"touch_go": bool}` | Toggle touch-go |
| `/rpc/Slide.Config.Motor` | `{"maxcurrent": n, "calib_current": n}` | Set motor strength — the app rejects `maxcurrent` > 1500 or `calib_current` > 1450 before ever calling this, the ceiling [goslide-api](https://github.com/ualex73/goslide-api) hard-codes since Slide itself doesn't publish a rated max |
| `/rpc/Slide.Config.WiFi` | `{"ssid": "", "pass": ""}` | Reconfigure Wi-Fi |
| `/rpc/Slide.Get.Motor` † | — | Current motor strength |
| `/rpc/Sys.GetInfo` † | — | Firmware/system info, incl. current Wi-Fi SSID under `wifi.ssid` |
| `/rpc/Slide.GetFirmware` † | — | Firmware identification (`slide_id`/`mac`/`firmware_version`) |
| `/rpc/Slide.Get.Location` † | — | Configured home coordinates (sunrise/sunset automations) |
| `/rpc/Config.Get` † | — | Full Mongoose device config — Wi-Fi, MQTT/cloud, HomeKit pairing, RPC, OTA, motor tuning, etc. **Contains plaintext secrets** (Wi-Fi/MQTT passwords, HomeKit pairing verifier/salt) — anything that reads this must redact those before displaying or logging it; see `SlideConfigRedactor` |

† Undocumented — not in any of the cited integrations. The firmware's `Server:
Mongoose/6.18` response header is a tell that it uses [Cesanta
Mongoose](https://github.com/cesanta/mongoose)'s RPC framework, which has a
standard, built-in introspection method: `POST /rpc/RPC.List` returns every RPC
handler the firmware registers (a JSON array of names), and `POST /rpc/RPC.Describe`
with `{"name": "..."}` returns that handler's argument shape without invoking it.
That's how `Slide.Get.Motor`, the `wifi` field on `Sys.GetInfo`, and the three rows
above it were found, and also how the case mismatch on
`Slide.TouchGo`/`Slide.Config.WiFi` above was caught — the cited integrations
document `Slide.touchGo`/`Slide.Config.Wifi`, which 404 on current firmware since
Mongoose RPC dispatch is case-sensitive. If a call to one of these starts 404ing
after a firmware update, re-run `RPC.List` against the device and diff it against
this table rather than assuming the app's code is still right.

`Config.Get` is worth calling out specifically: it's a *generic* Mongoose endpoint
(not under the `Slide.*` namespace, and not Slide-specific — every Mongoose-based
device exposes it), and it dumps the device's entire persisted config verbatim,
secrets included. `SlideConfigRedactor.RedactInPlace` strips known-sensitive fields
(`pass`, `verifier`, `salt`, `mfi_token`, `extra_http_headers`) by key name,
case-insensitively, wherever they appear in the tree — extend that allowlist if a
firmware update adds a new secret under a different name, rather than assuming
"it's fine, nobody will notice."

## Development

```sh
dotnet build
dotnet test
DATA_DIR=./data ASPNETCORE_URLS=http://127.0.0.1:5271 dotnet run --project src/SlideControl.Web
```

To add an EF Core migration after changing `SlideDeviceEntity`:

```sh
dotnet tool install --global dotnet-ef   # once
dotnet ef migrations add <Name> --project src/SlideControl.Infrastructure --startup-project src/SlideControl.Infrastructure --output-dir Persistence/Migrations
```

Migrations are applied automatically on startup (`app.Services.MigrateSlideDatabaseAsync()` in `Program.cs`).
