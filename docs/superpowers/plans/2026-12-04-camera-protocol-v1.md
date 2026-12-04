# Camera Protocol v1 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make camera subscribe and `CameraRenderer` work against Rust server build 27096015+.

**Architecture:** Core sends `version = 1` and the known tree cells on subscribe, recording cells
from `AppTreeCells` broadcasts. The renderer gets an internal `SamplePattern` (4×5 tiles × 20
phases) and an internal `RayDataDecoder` (stored mode + an LZMA-style range decoder mirroring the
server's `RaycastOutputRangeCodeJob`), pinned by a test-only port of the server encoder.

**Tech Stack:** C# latest, netstandard2.0 + net10.0, xUnit, ImageSharp 2.1.13, protobuf-net.

**Spec:** `docs/superpowers/specs/2026-12-04-camera-protocol-v1-design.md`. The decompiled server
sources it quotes are in the session scratchpad
(`…/scratchpad/acs/CompanionServer.Cameras/RaycastOutputRangeCodeJob.cs`,
`RaycastSamplePositionsJob.cs`, `RaycastRaySetupJob.cs`); re-create them per
`tools/update-proto/README.md` + the `camera-protocol-v1-pr2` memory if gone.

## Global Constraints

- All analyzer warnings are errors; netstandard2.0 has no `ArgumentOutOfRangeException.ThrowIf*`,
  no `Span`-only APIs unless `System.Memory` is referenced (it is not in `RustPlusApi.Camera`).
- 100% line/branch coverage for new code; `RustPlusErrorCode` values are appended, never renumbered.
- Ray packing: `distance << 16 | alignment << 8 | material`; sky = `1023 << 16` (= 67043328).
- Range coder constants (verbatim from the server): probability bits 12 (one = 4096, init 2048),
  adapt shift 4, top `1 << 24`; context bases CopyLeft 0, CopyUp 242, Class 363,
  DistanceZero 2299, DistanceSign 2619, DistanceGammas 2699, DistanceDirectGammas 5259,
  AlignmentZero 6059, AlignmentSign 6079, AlignmentGammas 6089, AlignmentTrees 6889, total 7593,
  gamma block 80; classes 0–7 material, 8 sky, 9 escape, 10 none.
- Phase tables: `PhaseX = {0,2,2,0,1,3,1,3,1,3,0,2,1,3,0,2,0,1,2,3}`,
  `PhaseY = {0,2,0,2,1,1,3,3,0,0,1,1,2,2,3,3,4,4,4,4}`, tile 4×5, 20 phases.
- Format with `dotnet jb cleanupcode RustPlusApi.sln --profile="ReformatAndReorder"` before push.

## Review Focus

- A frame whose `SampleOffset + SampleCount` runs past the end of the cycle → wraps to the start,
  neighbour rules included (Task 3 `Decode_WrapsAroundTheEndOfTheCycle`).
- Camera sizes that are not multiples of 4×5 (padding positions) → padding samples are decoded
  but never painted (Task 4 `AddRays_PaddingSamples_AreNotPainted`, size 7×6).
- Truncated range-coded data → `InvalidDataException`, never a hang or garbage
  (Task 3 `Decode_TruncatedRangeCodedData_Throws`).
- Negative or huge `SampleOffset` from a hostile server → reduced modulo the cycle
  (Task 4 `AddRays_NegativeSampleOffset_IsReducedModuloTheCycle`).
- Reconnecting the same client to a restarted server → no stale known cells
  (Task 2 `SubscribeToCameraAsync_AfterReconnect_SendsNoKnownTreeCells`).

---

### Task 1: Camera-subscribe error codes

**Files:**
- Modify: `src/RustPlusApi/Data/RustPlusErrorCode.cs`, `src/RustPlusApi/Utils/ResponseHelper.cs`
- Test: `tests/RustPlusApi.UnitTests/ErrorCodeTests.cs`

**Interfaces:** Produces `RustPlusErrorCode.UpdateApp = 16`, `PlayerOnline = 17`, `InvalidId = 18`.

- [ ] **Step 1:** Extend the existing identifier→code theory with `("update_app", UpdateApp)`,
  `("player_online", PlayerOnline)`, `("invalid_id", InvalidId)`, and pin the three numeric values.
- [ ] **Step 2:** Run `dotnet test tests/RustPlusApi.UnitTests --filter FullyQualifiedName~ErrorCode`; expect compile failure.
- [ ] **Step 3:** Add the members (XML docs from the server's meaning: `update_app` = requested camera
  view version below 1; `player_online` = the paired player is in game, cameras are viewable only
  while offline; `invalid_id` = empty camera id) and the three switch arms.
- [ ] **Step 4:** Re-run; expect PASS.

### Task 2: Subscribe sends view version 1 and the known tree cells

**Files:**
- Modify: `src/RustPlusApi/RustPlus.cs` (`SubscribeToCameraAsync`, `ParseNotification`),
  `src/RustPlusApi/RustPlusSocket.cs` (`ConnectAsync` calls a new hook)
- Test: `tests/RustPlusApi.IntegrationTests/CameraClientTests.cs`, `tests/RustPlusApi.MockServer/MockResponses.cs`

**Interfaces:**
- Produces: `private protected virtual void OnConnecting()` on `RustPlusSocket`, invoked at the
  start of `ConnectAsync`; `MockResponses.CameraTreesBroadcast(params (uint Index, uint Version)[] cells)`.

- [ ] **Step 1:** Integration tests capturing the `AppCameraSubscribe` the mock server receives
  (responder pattern of `KickFromTeamAsync_SendsSteamIdAndReportsSuccess`):
  - `SubscribeToCameraAsync_RequestsViewVersion1`: `Assert.Equal(1u, subscribe.Version)`, `Assert.Empty(subscribe.KnownTreeCells)`.
  - `SubscribeToCameraAsync_AfterTreeCells_SendsThemAsKnown`: broadcast cells (5, 7) and (9, 3), then (5, 8);
    the next subscribe carries exactly `{5UL << 32 | 8, 9UL << 32 | 3}` (order-agnostic).
  - `SubscribeToCameraAsync_AfterReconnect_SendsNoKnownTreeCells`: cells broadcast, `ConnectAsync` again, subscribe → empty.
  Broadcasts must be observed before subscribing: wait on a second, later broadcast (e.g. camera rays)
  or poll, since broadcasts carry no seq.
- [ ] **Step 2:** Run the three; expect FAIL (`Version` 0, no cells).
- [ ] **Step 3:** Implement: `const uint CameraViewVersion = 1`; a
  `ConcurrentDictionary<uint, uint> _knownTreeCells` filled in `ParseNotification` when
  `broadcast.CameraTrees is not null` (record each cell's `Index`→`Version`, then `return` so it is not
  logged as unknown); `OnConnecting` override clears it.
- [ ] **Step 4:** Re-run the camera client tests and `RustPlusParseNotificationTests`; expect PASS.

### Task 3: Sample pattern and ray-data decoder

**Files:**
- Create: `src/RustPlusApi.Camera/SamplePattern.cs`, `src/RustPlusApi.Camera/RayDataDecoder.cs`
- Create (test-only): `tests/RustPlusApi.Camera.UnitTests/RayDataEncoder.cs`
- Test: `tests/RustPlusApi.Camera.UnitTests/SamplePatternTests.cs`, `RayDataDecoderTests.cs`

**Interfaces:**
- Produces:
  - `internal sealed class SamplePattern(int width, int height)` with `int TilesX`, `int TilesPerPhase`,
    `int CycleLength`, `int PixelAt(int cycleIndex)` → `y * width + x`, or `-1` for padding.
  - `internal static class RayDataDecoder` with
    `int[] Decode(byte[] rayData, int? sampleCount, int sampleOffset, SamplePattern pattern)`;
    `sampleOffset` must already be in `[0, CycleLength)`. Throws `InvalidDataException` per the spec list.
  - Test-only `internal static class RayDataEncoder` with
    `byte[] Encode(int[] rays, int sampleOffset, SamplePattern pattern)` (server algorithm including the
    stored fallback) and `byte[] EncodeStored(int[] rays)`.

- [ ] **Step 1:** `SamplePatternTests`: 8×10 → `TilesX 2`, `TilesPerPhase 4`, `CycleLength 80`, every pixel
  appears exactly once and no padding; 7×6 → `TilesX 2`, `TilesPerPhase 4`, `CycleLength 80`, each of the
  42 pixels exactly once, 38 padding; `PixelAt(0) == 0`; the first phase-1 entry of 8×10 is pixel
  `(2, 2)` = `2 * 8 + 2`.
- [ ] **Step 2:** `RayDataDecoderTests`:
  - stored: `[1, 0x80, 0xFF, 0x02]` with count 1 → `[(515 << 16) | (63 << 8) | 2]`.
  - round trips through `RayDataEncoder.Encode`, seeded `Random(1234)`, each asserting
    `Decode(...) == rays` exactly: flat scene (one value), sky-only, gradients (distance ±1..±200 steps,
    alignment drift) per class 0–7, escape materials 8–255, mixed noise (forces the stored fallback:
    assert first byte 1), counts 1 / 37 / full cycle, sizes 160×90, 320×180, 7×6.
  - `Decode_WrapsAroundTheEndOfTheCycle`: offset `CycleLength - 5`, count 40.
  - malformed → `InvalidDataException`: first byte 2; range-coded without count; count above
    `CycleLength`; stored payload of `1 + 3n - 1` bytes; truncated range-coded data (drop the last byte
    of a valid encoding); empty array with count > 0.
- [ ] **Step 3:** Run; expect compile failure.
- [ ] **Step 4:** Write `RayDataEncoder` as a faithful port of `RaycastOutputRangeCodeJob` (same
  contexts, `Bit`/`Direct`/`Tree`/`Gamma`, carry/cache `ShiftLow`, 5-byte flush, stored fallback when
  `encodedLength >= 1 + 3 * count`).
- [ ] **Step 5:** Implement `SamplePattern` (per `RaycastSamplePositionsJob`) and `RayDataDecoder`, the
  exact mirror: range decoder init reads bytes 1–4 as big-endian code, `range = uint.MaxValue`; bit:
  `bound = (range >> 12) * p`, `code < bound` → 0; normalise below `1 << 24` by shifting in the next byte
  (a read past the end throws); per sample the neighbour/class/prediction logic of the encoder in
  reverse; gamma: unary count via `contexts + min(i, 15)` (more than 30 → throw), then the encoder's
  bit layout; reject class > 9 and decoded distance outside 0–1023 or alignment outside 0–63.
- [ ] **Step 6:** Run; expect PASS. Commit.

### Task 4: `CameraRenderer` on the new decoder

**Files:**
- Modify: `src/RustPlusApi.Camera/CameraRenderer.cs`, `src/RustPlusApi/Data/Cameras/CameraFrame.cs` (XML docs)
- Delete: `src/RustPlusApi.Camera/IndexGenerator.cs`, `tests/RustPlusApi.Camera.UnitTests/IndexGeneratorTests.cs`,
  `tests/RustPlusApi.Camera.UnitTests/CameraRendererGoldenTests.cs`, `tests/RustPlusApi.Camera.UnitTests/Fixtures/*`
- Test: rewrite `tests/RustPlusApi.Camera.UnitTests/CameraRendererTests.cs`

**Interfaces:** Consumes `SamplePattern`, `RayDataDecoder`, `RayDataEncoder` (Task 3). Public API unchanged.

- [ ] **Step 1:** Rewrite the renderer tests on stored-mode and encoder-built frames: keep the constructor
  and empty-render tests; sample `j` paints `pattern.PixelAt(offset + j)` (image y flipped); palette ×
  alignment colours for materials 0–7 and `material % 8` for escape materials; sky colour; later frame
  overwrites; `AddRays_PaddingSamples_AreNotPainted` (7×6); `AddRays_NegativeSampleOffset_IsReducedModuloTheCycle`;
  empty `RayData` is a no-op; malformed data surfaces as `InvalidDataException`.
- [ ] **Step 2:** Run; expect FAIL on placement.
- [ ] **Step 3:** Replace the old decode loop: `var start = ((frame.SampleOffset % n) + n) % n`; decode;
  paint `PixelAt((start + j) % n)` when `>= 0`. Delete `BuildSamplePositionBuffer`, `Store`/`Load`, and the
  `ToByte` clamping arms the bounded inputs can no longer reach. Update the `CameraFrame` docs
  (`SampleOffset`, `RayData`, `Distance`) and the class remarks.
- [ ] **Step 4:** Run the whole Camera unit + integration suites; expect PASS. Commit.

### Task 5: Capture sample, docs, verification

**Files:**
- Modify: `samples/RustPlus.Camera.ConsoleApp/Features/CameraCapture.cs`, `docs/articles/cameras.md`,
  `docs/development/testing.md` (Stryker survivors / fixtures note if they change)

- [ ] **Step 1:** Capture output records `SampleCount`, `SampleJitter`, `JitterSeed` per frame.
- [ ] **Step 2:** Docs: encoding, tile pattern, `SampleOffset`, `Distance`, the new error codes.
- [ ] **Step 3:** `dotnet build`; `DOTNET_ROLL_FORWARD=LatestMajor dotnet test RustPlusApi.sln`;
  `DOTNET_ROLL_FORWARD=LatestMajor tools/coverage/report.sh` (gate OK, touched classes 100%);
  Stryker on `RustPlusApi.Camera` (≥ 90%, survivors explained).
- [ ] **Step 4:** Format, commit, push, open the `fix(camera)` PR; ask the owner for a live capture to
  re-create golden fixtures.
