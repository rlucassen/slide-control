# Slide Control

A self-hosted web UI for [ROBBshop](https://www.robbshop.nl/) "Slide" curtain motors
(made by Innovation in Motion), written in C#/.NET so it's easy to maintain myself.
Runs as a single Docker container, talks directly to your Slide devices over their
local HTTP API — no cloud account involved. The official Slide app's re-calibration
and setup flow didn't work reliably for me, and re-calibration is something this
device needs fairly often, so this exists to do that (and everything else) locally.

## Features

- Open / close / stop, precise position control (0–100%)
- Touch-Go on/off
- Calibration
- Motor strength tuning (max current / calibration current), capped at 1500/1450 —
  see `SlideMotorConfig` — since Innovation in Motion has never published a rated
  max and exceeding it risks straining or overheating the motor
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

## Slide's local HTTP API

No official API docs exist for these devices. **[`openapi.yaml`](./openapi.yaml)**
documents all 57 RPC endpoints the firmware registers (found via its own
`RPC.List`/`RPC.Describe` introspection) — request/response shapes, and how
confident each one is (confirmed by observing real traffic vs. inferred from the
firmware's own introspection vs. an educated guess from a field name). This app
itself only calls 12 of them (tagged `slide-control-app` in the spec); the rest
are documented for completeness, not because anything here uses them. Also
browsable in-app at `/api-docs`.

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
