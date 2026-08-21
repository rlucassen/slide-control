# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

A self-hosted C#/.NET (Blazor Server) web UI, packaged as a single Docker container,
that controls ROBBshop "Slide" curtain motors (Innovation in Motion hardware) over
their local HTTP API. No official API docs exist for this API — see
`openapi.yaml` at the repo root for every endpoint this app calls, with a
per-endpoint confidence note (confirmed by observed traffic vs. inferred from the
firmware's own introspection vs. an educated guess).

Three-project solution:

- `src/SlideControl.Core` — domain models, `ISlideClient`/`SlideClient` (the API
  surface), hand-rolled digest auth (`DigestAuthHandler`), `INetworkScanner`, and the
  `SlidePollingService` background poller. No EF/web dependency — pure domain +
  networking.
- `src/SlideControl.Infrastructure` — EF Core (SQLite) persistence and device-code
  encryption (`ISlideDeviceRepository`/`SlideDeviceRepository`, ASP.NET Core Data
  Protection). Owns the only place that converts between the plaintext domain model
  and the encrypted-at-rest entity.
- `src/SlideControl.Web` — Blazor Server pages (Interactive Server render mode) and
  the composition root (`Program.cs`).

This folder builds the image only — it doesn't run it. `./build-and-push.sh` builds
and pushes to the private registry (`registry.internal`); the runtime compose file
lives separately in `/docker/slide-control` (see that folder's README, and
`/docker/registry/README.md` for the registry workflow this follows). Runtime
configuration (port, poll interval, web UI auth) is set there via `.env`, not here.

## Commands

```bash
dotnet build
dotnet test

# Run locally against a scratch data dir (don't point this at the container's real
# ./data unless you mean to)
DATA_DIR=/tmp/slidecontrol-data ASPNETCORE_URLS=http://127.0.0.1:5271 dotnet run --project src/SlideControl.Web

# New EF Core migration after changing SlideDeviceEntity
dotnet ef migrations add <Name> --project src/SlideControl.Infrastructure --startup-project src/SlideControl.Infrastructure --output-dir Persistence/Migrations
```

## Non-obvious constraints

- **No real Slide device is available for testing in most dev environments.**
  `SlideClientTests` exercises the full request/response shape (including the
  digest challenge/retry round trip) against a fake `HttpMessageHandler` instead —
  keep new API calls covered the same way rather than assuming you can hit a real
  device.
- **Endpoint names are case-sensitive on current firmware, and auth isn't uniformly
  required** — see `openapi.yaml` for specifics (e.g. `Slide.TouchGo`/
  `Slide.Config.WiFi`, not the lowercase-letter variants a naive guess might use).
  `Slide.Get.Motor` and `Sys.GetInfo`'s `wifi.ssid` were found via the firmware's own
  Mongoose `RPC.List`/`RPC.Describe` introspection rather than any published source.
  If a device call starts 404ing, re-run that introspection against the real device
  before assuming the app's code is stale.
- **Digest auth is intentionally hand-rolled** (`DigestAuthHandler`) instead of using
  `SocketsHttpHandler.Credentials`, because embedded-device digest implementations
  are frequently slightly off-spec. It does a full challenge/response round trip on
  every request (no nonce/nc caching across calls) — simpler and more robust than it
  is efficient, which is the right trade for a handful of home-automation devices.
  Credentials are attached per-request via `DigestAuthHandler.CredentialsKey` in
  `HttpRequestMessage.Options` (not baked into the handler), so the same shared
  `HttpClient`/handler pipeline works for every device's different code.
- **Network scanning only works with `network_mode: host`** (see docker-compose.yml)
  because the local API has no mDNS/zeroconf — discovery means probing IPs directly,
  which requires being on the real LAN subnet, not Docker's bridge network. Adding a
  device by IP always works regardless, and must keep working even if scanning is
  unavailable in a given environment (Docker Desktop, restricted network modes,
  etc.).
- **Device codes are encrypted at rest** via ASP.NET Core Data Protection
  (`SlideDeviceRepository`'s protector purpose is `SlideControl.DeviceCode.v1` —
  never change that string for an existing deployment, it would make every stored
  code unrecoverable). The key ring persists to `/data/keys` alongside the SQLite db;
  both must be in the same bind-mounted volume or pairings break across restarts.
