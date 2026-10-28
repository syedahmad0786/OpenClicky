# Shared Windows audio source adapter

Scope: only microphone / render-loopback source capture for the parent's unified recording pipeline. No UI, meeting recorder/controller, playback, upload, ffmpeg, scheduler, solution edits, or existing recorder changes. Targets net8.0-windows; NAudio pinned to exactly [2.2.1] (MIT), matching the existing Input version.

## Public integration API

- `AudioSourceDescriptor(Id, Label, AudioSourceKind)`; kinds `Microphone`, `RenderLoopback`.
- `WasapiAudioSourceFactory`: inert constructor. Explicit `ListActiveEndpoints(kind)` is the parent's picker boundary. `Create(selected)` resolves only the selected ID with `GetDevice`, validates active state and capture/render flow, and never uses a default endpoint. This low-level production factory is privileged: call it via the group, not directly from UI code.
- `IAudioSourceFactory.Create(selected)` / `IAudioSampleSource`: injected event/sample seam. Implementations must release partial resources if Create throws; lifecycle methods should return promptly. The factory may not return an alternate endpoint.
- `CaptureGroup(factory, selectedSources, artifactDirectory, limits?)`: requires an explicitly supplied factory; no default production factory. Constructor copies descriptors and validates values only. No enumeration, source creation, directories, or capture.
- `StartAsync(CaptureConsent, CancellationToken)`: validates a snapshot of all `SourceConsent(EndpointId, Kind, ExplicitlyGranted, AcknowledgesSystemWideAudio)` entries before filesystem/device work. Consent is source-bound, exact, complete, and non-transferable. Loopback scope is **all audio routed to the chosen render endpoint**, not a single app/meeting. The parent must explain this scope and obtain fresh explicit human consent; these boolean DTOs are not a UI or authentication system.
- `SelectedSources`: read-only selected descriptor copy. `Completion`: await automatic/manual stop result without requesting stop. `StopAsync(reason?)`: idempotent bounded stop, same task/result on repeated calls. `DisposeAsync`: stops and unregisters cancellation. Group is single-use.
- `CaptureResult`: tracks, UTC request time, elapsed wall duration, aggregate `ConfirmedStopped`, first stop reason.
- `TrackResult`: source descriptor, local owned GUID-named WAV path (nullable if setup failed), start-request/first-callback UTC timestamps, **sample duration**, sample-byte count, confirmed-stop flag, error, bounded callback timing list. A partial WAV can still be returned on failure; inspect Error and stop status.

Parent integration: explicit picker -> explain mic/system scope -> consent manifest -> construct group with production factory -> StartAsync -> await Completion or StopAsync -> compose returned local tracks. No parent integration has been performed in this change.

## Bounds and failure semantics

Defaults: 20 minutes; maximum configurable duration 60 minutes; total WAV artifact budget 128 MiB (configurable downward, minimum 4096 bytes); stop timeout 3 seconds (10 ms to 10 seconds). At most two sources, one of each kind, no duplicate endpoint IDs. Each WAV reserves 128 header bytes inside the aggregate budget. Formats have bounded block alignment, channels, sample rate and extension size. Incoming callbacks are capped at 4 MiB and 100,000 timing entries per track; hitting these bounds stops capture. Writes are block-aligned; at most one incomplete frame is buffered and a final incomplete frame is discarded. There is no unbounded sample queue.

Start waits at most StopTimeout then initiates a stop with another bounded wait. Stop rejects subsequent writes immediately, requests source stop outside the write lock, waits at most StopTimeout, and finalizes WAV headers. Stop requests and dispose are attempted on worker tasks so a blocked native lifecycle call cannot hold the caller forever. Ordinary local filesystem operations are synchronous and assume a healthy trusted local disk. A native call that never returns cannot be safely force-killed in-process: such a result is UNKNOWN (`ConfirmedStopped=false`), not 'stopped', and the parent must not claim privacy-safe cessation. Late factory completion is disposed without Start. Missing stop acknowledgement still triggers a bounded-wait dispose attempt; disposal alone does not prove cessation. A late acknowledgement does not rewrite an already-issued result. At most the per-source lifecycle workers may remain if the driver itself hangs; there is no new scheduler.

A source stop event confirms cessation, including a source failure event. If factory acquisition fails before returning any source, no source was acquired and the group reports that source stopped with its error. Factory implementations own partial-acquisition cleanup. Known setup failures are surfaced in Completion/result; invalid consent and timeout/cancellation also throw from StartAsync.

## Loopback idle periods and timing fidelity

No speaker silence is played, and no playback API is used. NAudio loopback can emit no callbacks while the endpoint is idle. WAVs contain **only delivered sample frames**, so an idle loopback WAV can be empty and internal idle gaps are not silently represented as recorded silence. Its sample duration can be substantially shorter than wall duration. `Timing` records callback arrival on the group's monotonic Stopwatch plus byte offset and callback count, allowing the parent to approximate gaps during composition. These are callback-arrival estimates, not WASAPI hardware clock/QPC packet timestamps. Independent endpoints can drift; startup latency, callback buffering and partial frames prevent sample-perfect synchronization. Do not align solely by WAV duration or claim sample-perfect fidelity. Exact reconstruction requires a later packet-clock implementation or explicitly approximate parent composition.

## Artifact ownership / retention

Caller supplies a trusted local application-owned directory. Each track uses a collision-resistant `audio-<GUID>.wav` basename; IDs/labels are never used as paths. The adapter does not delete persisted recordings on disposal, replay them, upload them, or decide retention. The trusted parent application owns persisted media retention, access control and deletion policy. Timing metadata is returned in memory; the parent must persist it if needed for later composition.

## Verification boundary

Tests compile only Contracts.cs and CaptureGroup.cs directly, deliberately with **no production project reference and no compilation of WasapiAudioSourceFactory.cs**. All sources are injected fakes and all WAVs are in disposable test temp directories. Even invalid-consent regressions cannot fall through to a production default factory: none exists in the test assembly. Tests never instantiate native factories or enumerate endpoints. NAudio is used only for WAV encoding/decoding in tests.

Native microphone/loopback acceptance is PENDING. No real devices were enumerated/opened/captured by validation. Parent picker/consent UI and unified recording composition remain the parent's work. Tests and build establish only source-level/injected behavior, not production device performance, unplug handling, driver stop guarantees or sample-perfect alignment.
