# Camera protocol v1 (server build 27096015)

**Date:** 2026-12-04
**Status:** Scope agreed with the owner 2026-12-04 (option "C": make cameras work again, including
the renderer; the 3D entity view and tree data are a later, separate design). The calls below that
the owner did not make explicitly are marked *(our call)*.
**Scope:** `RustPlusApi` (camera subscribe, tree-cell bookkeeping, error codes),
`RustPlusApi.Camera` (`CameraRenderer`), the `RustPlus.Camera.ConsoleApp` capture mode, docs.
Follows PR #163, which applied the proto for the same build.

## Why

The December 2026 Rust update (build 27096015; 27133316 is identical) broke every camera feature of
the library on current servers. Read from the decompiled server (`Assembly-CSharp.dll`,
`CompanionServer.Handlers.CameraSubscribe` and `CompanionServer.Cameras.*`):

1. **Subscribe is gated on a view version.** `AppCameraSubscribe.version < 1` is answered with the
   error `update_app`. The library never sets it, so `SubscribeToCameraAsync` and
   `CameraController.SubscribeAsync` fail outright.
2. **Ray data has a new encoding.** The byte-oriented lookback codec is gone. `RayData` is now either
   - an adaptive binary range coder (LZMA-style carry/cache encoder, 12-bit probabilities, shift-4
     adaptation, 7593 contexts) that predicts each sample from its left and upper neighbours in the
     sampling tile grid (`RaycastOutputRangeCodeJob`), first byte `0`; or
   - "stored" mode, first byte `1`, then 3 raw bytes per sample (`dist >> 2`,
     `(dist & 3) << 6 | alignment`, `material`), used when compression would not pay off.
   The coder does not encode its own length: the new `AppCameraRays.sample_count` gives it.
3. **The sampling pattern changed.** The seed-1337 shuffle is gone. Samples walk 4×5-pixel tiles in
   20 fixed phases (`RaycastSamplePositionsJob`); the cycle is `tilesPerPhase × 20` long, padded with
   `(-1, -1)` where a tile overhangs the image (the server casts a zero-length ray there, which
   encodes as sky).
4. **Jitter does not matter for a pixel image.** `sample_jitter` / `jitter_seed` move each ray by at
   most ±0.5 px inside its own pixel; the sample still belongs to the same pixel.
5. **Views.** Version 1 = `AppCameraRays` + `AppTreeCells`. Version 2 adds `AppCameraView`, but only
   for Rust+ premium subscribers (anyone else is silently granted 1). `skip_rays` is honoured at
   version 2 only. The granted version is echoed in `AppCameraInfo.version`.
6. **Trees.** Every viewer gets the trees and bushes within 500 m as `AppTreeCells` broadcasts, per
   world-grid cell, 9 bytes per tree, at most 48 KB per broadcast. The client reports the cells it
   already holds as `known_tree_cells` (`index << 32 | version`) on subscribe; the server resets
   its per-connection bookkeeping to exactly that list on every subscribe.

The ray payload itself is unchanged: distance 10 bits, alignment 6 bits, material 8 bits; sky is
`1023 << 16`; materials 0–7 are the same (default, terrain, water, rock, stones, wood, metal,
player), so the renderer's palette stays.

## Goals

- `SubscribeToCameraAsync` / `CameraController` work against current servers.
- `CameraRenderer` renders current frames correctly.
- Re-subscribing (the controller's 10 s keep-alive) does not re-download every tree.

## Non-goals

- Surfacing `AppCameraView` or `AppTreeCells` as public API, requesting view version 2, or
  `skip_rays`. That is the later design.
- Drawing trees into the rendered image.
- Using jitter for sub-pixel accuracy.
- Keeping the old decoder: every server force-updates monthly, so nothing still speaks it.

## Anti-goals

- A decoder that hangs, allocates unboundedly, or indexes out of range on hostile or truncated
  data. The data comes from the server and is untrusted, as the constructor's dimension checks
  already assume.
- A test suite that only proves the decoder agrees with itself.

## Approaches considered

| | Approach | Trade-off |
|---|---|---|
| **A (chosen)** | Port the decoder as the mirror of `RaycastOutputRangeCodeJob`; pin it with a test-only port of the encoder (round trips over every path) plus live-captured golden fixtures | Round trips alone can't catch a mistake made identically on both sides; the live fixtures can. |
| B | Run the real server encoder in tests | Not possible: it is a Burst job over Unity `NativeArray`, which needs the native engine. |
| C | Keep both codecs and switch on the presence of `SampleCount` | Dead code for a protocol no server speaks any more. |

## Design

### Core (`RustPlusApi`)

- `SubscribeToCameraAsync` sends `version = 1` *(our call: version 2 needs premium and yields data
  the library does not surface yet)* and `known_tree_cells` from the tree-cell cache.
- **Tree-cell cache** *(our call)*: `RustPlus` records `(index, version)` for every cell of every
  `AppTreeCells` broadcast, thread-safe, and passes the set on each subscribe. Cell versions are
  server-global (not per camera), so one cache per connection is correct. It is cleared on
  `ConnectAsync` (a restarted server renumbers versions). `AppTreeCells` broadcasts are now
  consumed, so they no longer log as "unknown broadcast" warnings. No public API change.
- `RustPlusErrorCode` gains `UpdateApp`, `PlayerOnline` and `InvalidId` (appended, per the enum's
  numbering contract), mapped from `update_app`, `player_online` and `invalid_id`.

### Renderer (`RustPlusApi.Camera`)

- Internal `SamplePattern(width, height)`: the tile cycle as pixel indices (or -1), plus `TilesX`,
  `TilesPerPhase` and `CycleLength` for the decoder's neighbour rules.
- Internal `RayDataDecoder.Decode(rayData, sampleCount, sampleOffset, pattern) → int[]`: stored mode
  or the range coder, returning packed rays (`dist << 16 | alignment << 8 | material`).
- `CameraRenderer.AddRays` decodes, then writes sample `j` to the pixel at pattern position
  `(sampleOffset + j) mod cycle`, skipping padding. `Render` is unchanged (palette, sky, y flip).
- `IndexGenerator` is deleted.
- **Malformed input** throws `InvalidDataException` from `AddRays` *(our call)*: a first byte other
  than 0/1, a range-coded frame without `SampleCount`, a sample count beyond the pattern cycle, a
  stored payload too short for its count, a read past the end of the range-coded data (a correct
  stream never needs one), a class code above 9, a gamma code longer than 30 bits, or a predicted
  value outside its 10/6-bit range. Every loop is bounded by `sampleCount`, so it always ends.
- `SampleOffset` is reduced modulo the cycle, so a negative or huge offset cannot index out of
  range.

### Capture sample and fixtures

- The capture mode records `SampleCount` (and the jitter fields) per frame.
- The five June 2026 fixtures and their golden test are removed: they hold old-protocol data that
  no longer decodes. New fixtures are captured live with the updated sample and approved visually
  by the owner.

### Docs

- `docs/articles/cameras.md` and the `CameraFrame` XML docs: the encoding, `SampleOffset` (an index
  into the tile cycle) and `Distance`. `Distance` is your distance to the camera divided by the
  camera's range (0–1), not the ray range; the old doc said otherwise.

## Left to the builder

- Exact test fixtures and seeds for the round trips.
- Whether the pattern caches per resolution (the renderer builds it once per instance anyway).
