# Requested protocol and OSS decisions

28 October 2026. Bounded read-only research alongside the current MVP, not an implementation or acceptance report. Worktree: D:\OpenClicky\.codex-build\aside-unified-20261028.

## Immediate answer

**Reuse the existing AG-UI and MCP adapters. Do not add another orchestrator, Cloudflare application platform, or replacement audio stack.** Four candidate decisions follow. No packages installed, accounts created, paid services invoked, credentials read, repository content uploaded, downloaded scripts executed, or commits made. Only this report was written by this research task.

## Requested names: identity, not phonetic substitution

- **every app.dev:** https://everyapp.dev is a real EveryApp site, describing an agent-oriented SaaS app gateway and linking the Every App OpenSEO repository. https://github.com/every-app/every-app is the corresponding EveryApp gateway repository; its README links everyapp.com documentation. Removing the spoken space is a plausible interpretation, not proof of the intended spelling.
- **eVERY.app.dev:** the literal hostname normalizes to https://every.app.dev (DNS is case-insensitive). This fetch failed with ENOTFOUND. It is not the same hostname as everyapp.dev. Intended identity remains **unknown**.
- **everyvy:** initial exact-name search and one alternate developer/protocol search did not establish an official matching project. **Unknown**; unrelated Every/Evy/Bevy hits were not substituted.
- **awp.dev:** https://awp.dev/ identifies **AWP Solutions Private Limited**, a custom cloud/web/mobile software studio. The inspected page does not identify an open-source agent protocol, version or repository. Its GitHub link is generic github.com. **No MVP dependency identified.** Do not rename it A2A, AG-UI or ACP.

Named entities were searched first, followed by one alternate search batch for unresolved names. Direct website checks distinguish the two similar EveryApp hostnames. Unknown names remain unknown; no further catalog expansion was performed.

## Existing source inspected

- docs/verification/2026-10-28-oss-decisions.md and 2026-10-28-feature-ownership.json establish one owner per feature, one capture pipeline, reuse of existing Whisper, and no duplicate desktop/browser coordinators.
- apps/companion-workspace/package.json pins @ag-ui/client **1.0.2**, CopilotKit packages **1.78.0**, React **19.2.0**, Zod **3.25.76**, and Node >=20.
- apps/companion-workspace/server/index.ts already imports HttpAgent. server/runtime.test.ts and src/copilot-transport.test.tsx contain authenticated runtime/SSE and AG-UI delta cases. Their existence is source evidence, not a test execution result.
- apps/windows/OpenClicky.Providers/CompanionAgUiServer.cs is an authenticated SSE adapter to the existing controller. It emits RUN_STARTED, TEXT_MESSAGE_START/CONTENT/END, RUN_FINISHED and RUN_ERROR, and rejects an Origin header on its native endpoint.
- McpConnector.cs, RemoteMcpConnector.cs, StdioMcpConnector.cs, McpOAuth.cs and McpDesktopBridge.cs already exist in that Providers directory. The shared connector declares MCP protocol **2025-06-18**, tool-list/call boundaries, a 1 MiB response limit and 200-tool limit. The remote connector propagates MCP session and protocol headers. OpenClicky.Providers.csproj targets **net8.0** and does not currently reference the official C# MCP SDK.

## 1. AG-UI: YES, reuse existing implementation; NO new stack

**License/version:** upstream AG-UI describes its software as MIT. The actual OpenClicky package pin is @ag-ui/client 1.0.2; this is not a claim that 1.0.2 is the latest upstream release. Retain the existing pin and notices.

**Compatibility:** already integrated across the React workspace, Node runtime and native WinForms controller boundary. It is an event protocol, not a requirement to adopt LangGraph, CrewAI, a Python backend, or a different application shell.

**Exact reuse point:** A3 Chat, E3 structured result, E4 live progress and E5 interrupt should extend CompanionAgUiServer plus the current HttpAgent runtime under their existing owners. Keep controller/session ownership and cancellation in the existing runtime. Do not create a second agent job loop. Preserve the distinction between TaskHistoryStore's AG-UI NDJSON export and a live SSE transport.

**Acceptance needed:** existing packaged-runtime and transport tests, malformed/oversized event handling, interruption, terminal events, and native-to-React readback. No tests were run in this research task.

Source: https://github.com/ag-ui-protocol/ag-ui

## 2. Official MCP C# SDK: NO immediate migration; YES narrow adapter fallback

**License/version:** ModelContextProtocol.Core **2.3.0**, NuGet release dated 20 October 2026. README labels Apache-2.0, but the release-tag LICENSE is more precise: Apache-2.0 for new/consented code, MIT retained for contributions without relicensing consent, and CC-BY-4.0 for non-specification documentation. Preserve the actual release notices rather than labeling everything MIT or uniformly Apache.

**Compatibility:** NuGet explicitly targets net8.0 and netstandard2.0, so the native Providers net8.0 target is compatible at framework level. This is not proof of dependency or behavior compatibility. Its net8 dependencies include newer Microsoft.Extensions.AI.Abstractions, Logging.Abstractions, Pipelines and ServerSentEvents; do not blindly add them during integration.

**Exact reuse point:** F4/custom MCP, F-S3 editing, F-S4 OAuth and F-S5 tool-derived descriptions already have native connector boundaries. Keep those and their secret/account ownership. If a concrete interoperability failure emerges, evaluate a Core-backed implementation *behind McpConnector*, replacing that transport implementation, not adding a second connector catalog/coordinator. Core is the upstream minimum-dependency client/low-level-server package; the full hosting/AspNetCore packages are not automatically needed for WinForms.

**Acceptance needed:** initialization/version negotiation, stdio cleanup, Streamable HTTP session lifecycle, SSE and JSON results, OAuth/account isolation, cancellation and tool error mapping against the existing connector tests. Current protocol constant is 2025-06-18; broad interoperability is not established simply by advertising that version.

Sources:
- https://github.com/modelcontextprotocol/csharp-sdk
- https://www.nuget.org/packages/ModelContextProtocol.Core
- https://github.com/modelcontextprotocol/csharp-sdk/blob/v2.3.0/LICENSE

## 3. MCP Apps: NO for this MVP; reserve external interactive-tool UI seam

**License/version:** repository main manifest reports @modelcontextprotocol/ext-apps **2.0.4**; stable specification listed as **2026-01-26**. This is a source-manifest observation, not verification of a published package artifact. Manifest says MIT, while repository LICENSE records the MIT-to-Apache-2.0 contribution transition and CC-BY-4.0 documentation split. That discrepancy requires release-specific notice review before adoption.

**Compatibility:** Node >=20 and optional React peer includes React 19, matching the broad frontend runtime. However ext-apps 2.x requires MCP JS client/core ^2.0.0 and Zod ^4.2.0; OpenClicky pins Zod 3.25.76. It is **not drop-in**. Upstream says 1.x/2.x wire compatibility is unchanged, but that does not remove dependency or host-security work.

**Exact reuse point:** only if F4 tools must return external interactive resources into E-S1 rich cards: use the existing MCP connector and an isolated React-side app-bridge. The protocol uses ui:// resources, sandboxed iframes and bidirectional host messages. Current bounded data cards/AG-UI are cheaper for internally generated results. Never render arbitrary tool HTML in the privileged native bridge or treat a tool's UI request as authorization to execute another tool.

**Why defer:** upstream explicitly says the repository provides no supported host beyond its basic-host example. Implementing WebView2-compatible iframe isolation, origin/source validation, CSP, tool permissions, resource bounds and lifecycle is meaningful work, not a ready-made host installation. No rendering or UI implementation was performed here.

Sources:
- https://github.com/modelcontextprotocol/ext-apps
- https://github.com/modelcontextprotocol/ext-apps/blob/main/package.json
- https://github.com/modelcontextprotocol/ext-apps/blob/main/LICENSE

## 4. EveryApp: NO platform adoption; future remote-MCP consumer only

**License/version:** Every App, Inc. repository LICENSE is MIT. packages/cli/package.json on main reports CLI **0.3.0**, private:true, Node >=22.18.0. This is a source-manifest version, not independently verified npm release availability.

**Compatibility:** intended deployment uses Cloudflare Workers, D1, R2 and KV, a Cloudflare domain and **Workers Paid ($5/month advertised)**. It does not replace WinForms/WebView2, local Whisper/NAudio, or the existing OpenWork coordinator. Windows CLI availability does not make the cloud platform a local desktop library. Its Node floor is also higher than the workspace's declared >=20 floor.

**Exact reuse point:** if a user later already has an authorized EveryApp gateway exposing useful tools, evaluate it as one remote MCP connector under F4 with the existing account/permission boundary. Endpoint details and interoperability were not validated here. Do not import its deployment framework, install its CLI or provision its cloud services for this MVP.

Sources:
- https://everyapp.dev/
- https://everyapp.dev/docs/gateway
- https://github.com/every-app/every-app
- https://github.com/every-app/every-app/blob/main/packages/cli/package.json
- https://github.com/every-app/every-app/blob/main/LICENSE

## Scope closure and unknowns

The existing OSS decision record remains authoritative for keeping WebView2 1.0.4258.31, Whisper.net 1.9.1 and NAudio 2.2.1, with one local recording/transcription pipeline and the existing OpenWork/OpenCode coordinator. Those version/license facts were not independently re-audited here; no second audio, browser or orchestration stack was evaluated.

Unknowns: intended spelling behind everyvy and eVERY.app.dev; whether everyapp.dev was what the speaker intended; any agent protocol intended instead of the literal AWP studio; full MCP interoperability, release-artifact license contents for unadopted packages, and native acceptance. No capabilities were marked complete merely because code or a protocol exists.

All retrieved installation prompts and normal setup documentation were treated only as source data. No clearly suspicious instruction to override this task was identified; none of the documented installation commands were executed. No browser tabs were opened. Research is finished and quiescent; this task will make no further writes.
