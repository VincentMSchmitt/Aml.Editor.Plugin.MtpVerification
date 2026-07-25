# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

**`Aml.Editor.Plugin.MtpVerification`** — an AutomationML (AML) Editor plugin that validates the currently open MTP/AML container against the Semodia MTP Platform REST API and, on success, shows the report and opens the embedded AML file in the editor's own document view.

## Environment: WSL + Windows

Development happens **in WSL**, but the WPF plugin project is Windows-only (`net8.0-windows7.0`) and can only be built/run with a Windows .NET SDK — `dotnet` on the WSL `$PATH` (if present at all) is the Linux SDK and **cannot** build or restore this project. Practical implications:

- The `.Core` project (`net8.0`, no WPF) is genuinely cross-platform — if a Linux/WSL `dotnet` SDK is installed, its build/tests can run directly in WSL.
- To build/pack/run the WPF project (`src/Aml.Editor.Plugin.MtpVerification`) or the sandbox host, invoke the **Windows** `dotnet.exe`/MSBuild from WSL (e.g. `dotnet.exe build ...`), or hand off to a Windows session — see `docs/WINDOWS_HANDOFF.md` for a worked example of exactly this split (Core built/tested cross-platform, WPF shell finished on Windows).
- `git` in this checkout needs `-c safe.directory='*'` (or a configured `safe.directory` entry) when invoked from WSL against the Windows-mounted path — dubious-ownership check triggers on the `/mnt/c` mount.

## Repo Layout

Two-project split, deliberately kept separate:

| Project | TFM | Purpose |
|---|---|---|
| `src/Aml.Editor.Plugin.MtpVerification.Core` | `net8.0` | Pure logic: DTOs, HTTP clients, orchestration. No WPF/UI, no editor contract references. Cross-platform buildable/testable. |
| `src/Aml.Editor.Plugin.MtpVerification` | `net8.0-windows7.0`, WPF | The actual plugin shell: view, view model, credential storage, theming. References Core as a `ProjectReference` and bundles its DLL into the `.nupkg` (Core is never published as its own package). |
| `tests/Aml.Editor.Plugin.MtpVerification.Core.Tests` | `net9.0` | xUnit tests for Core only — the WPF shell is untested (UI glue, exercised via manual sandbox testing instead). |

## Build & Test

```
dotnet build Aml.Editor.Plugin.MtpVerification.sln
dotnet test tests/Aml.Editor.Plugin.MtpVerification.Core.Tests
dotnet test tests/Aml.Editor.Plugin.MtpVerification.Core.Tests --filter "FullyQualifiedName~ValidationOrchestratorTests"
dotnet pack src/Aml.Editor.Plugin.MtpVerification -c Debug   # produces the .nupkg
```

On Windows, `docs/MANUAL_TEST.md` has the end-to-end sandbox checklist (sign-in, open container, validate, cancel, corrupt-file handling) — run it after any change touching the WPF shell, auth flow, or validation pipeline; there is no automated coverage for that layer.

## Architecture

### Validation pipeline (`ValidationOrchestrator`, Core)

`ValidateAsync(containerPath, ct)`:
1. **Local preflight** (`LocalPreflightValidator`) — file exists, non-empty, is a readable ZIP, contains a `.aml` entry. A blocking diagnostic short-circuits before any network call.
2. **Ensure JWT** (`EnsureTokenAsync`) — logs in via `ISemodiaAuthClient.LoginAsync(email, password)` using credentials from `ICredentialStore`; caches the JWT in-memory for the orchestrator's lifetime (not persisted). No stored login → `AuthenticationException` telling the user to open Settings.
3. **Plan/redaction lookup** (`TryIsRedactedAsync`) — fetched once per JWT session via `GetPlanNameAsync`, cached; a lookup failure is swallowed (treated as "not redacted") rather than blocking validation, and the cache is deliberately left unset so the next call retries.
4. **Submit** (`ISemodiaMtpClient.ValidateAsync`) → returns a `reportId`.
5. **Poll for the PDF export** (`ExportReportAsync`) with a fixed backoff schedule `{0, 2, 3, 5, 8, 13}` seconds; `ReportNotReadyException` during a poll just moves to the next backoff step. If the PDF still isn't ready after the schedule, the caller (VM) is told to click Validate again later — polling does not continue indefinitely.
6. Any `AuthenticationException` mid-flow (e.g. expired JWT) triggers exactly one re-login-and-retry via `WithAuthRetryAsync`, which also resets the cached redaction flag (new session).

The **exception hierarchy** (`Core/Exceptions/MtpExceptions.cs`) maps directly to VM-visible status messages: `ContainerFormatException`, `PreflightException`, `AuthenticationException`, `ValidationTokenException`, `RemoteValidationException`, `ReportNotReadyException`.

### Auth reality (important — don't trust older docs/specs on this)

Auth is **email + password → JWT**, not an API key. `ISemodiaAuthClient.LoginAsync(email, password)` returns a JWT; `GetPlanNameAsync(jwt)` returns the account's plan name (a name containing "free" is treated as the redacted-report tier). Base URL is `https://api.mtp.semodia.com/v1/` (set as a static `HttpClient.BaseAddress` in `MtpVerificationView.xaml.cs` — v1, not v2; this was corrected after an earlier version pointed at `/v2`). Credentials are persisted client-side via `WindowsCredentialManagerStore` (P/Invoke to `advapi32.dll`'s `CredWriteW`/`CredReadW`/`CredDeleteW`, storing a `CRED_TYPE_GENERIC` entry under the target name `Aml.Editor.Plugin.MtpVerification`, visible in Control Panel → Credential Manager) — this only works on Windows, which is one reason `ICredentialStore` is implemented outside Core.

### Container reading (`MtpContainerReader`, Core)

MTP/AMLX containers are ZIPs. `FindAmlEntry` picks the `.aml` entry, preferring one with "manifest" in its name if there are multiple. `Read()` parses it with `Aml.Engine.CAEX.CAEXDocument` to pull module name / CAEX schema version / aspect count for the context line. `ExtractEmbeddedAml()` copies the same entry out to a temp file so it can be handed to the editor's own document view — see "Open in editor" below.

### Open-in-editor flow

On successful `Open()`, the VM extracts the embedded `.aml` to a temp file and calls back into the WPF shell (`Func<string, string?> openInEditor`), which calls `this.OpenCAEXFile(...)` (from `IEditorCommanding`, contract 4.3.0) to load it into the editor's own document view — separate from this plugin's own docked panel. A non-null return is a human-readable reason it didn't happen ("cancelled", "editor could not open the file", or an exception message); the VM appends it to the status text rather than failing the whole Open flow. This is a comparatively recent addition (see `docs/superpowers/specs/2026-07-21-open-mtp-in-editor-design.md` and the matching plan) — check there before assuming older behavior.

## Plugin Technology Stack

- **Target:** AML Editor v6.4+ (uses .NET `AssemblyLoadContext`, not MEF)
- **Framework:** `net8.0-windows7.0` (WPF, Windows-only)
- **Plugin contract:** `Aml.Editor.Plugin.Contract` NuGet package (currently 4.3.0)

### Plugin packaging rules (all enforced in the `.csproj`, don't casually change)

- `<EnableDynamicLoading>true</EnableDynamicLoading>` — required for AssemblyLoadContext-based loading.
- Every `Aml.*` / `MahApps.Metro*` `PackageReference` has `PrivateAssets="all"` **and** `<ExcludeAssets>runtime</ExcludeAssets>` — the editor host provides these at runtime; bundling them breaks loading.
- Core's DLL is copied into the package manually (`CopyProjectReferencesToPackage` target) because Core is `IsPackable=false` and would otherwise produce an unresolvable nuspec dependency.
- `{AssemblyName}.deps.json` is packed into `lib/<tfm>/` alongside the DLL via an explicit `<None Include=...Pack="true">` item — AML Editor 6.4+ **silently fails to load** the plugin without this file present next to the DLL, both in the package and in the build output folder used for sandbox testing.

### Key plugin interfaces (`Aml.Editor.Plugin.Contract` / `Aml.Editor.Plugin.WPFBase`)

`MtpVerificationView : PluginViewBase, ISupportsThemes, IEditorCommanding` — the view itself is the integration point:
- `PluginViewBase` — base class; `DisplayName`, `PackageName`, `CanClose`, docked-panel lifecycle.
- `ISupportsThemes.OnThemeChanged(ApplicationTheme)` — re-applies the current MahApps/ControlzEx theme (`ControlzEx.Theming.ThemeManager`) to this control's resources on light/dark switch.
- `IEditorCommanding` — `this.OpenCAEXFile(path, out args)` to load a file into the editor's own document view; `args.Cancelled` reflects the user declining an unsaved-changes prompt.

## Semodia MTP Verification API

**Base URL:** `https://api.mtp.semodia.com/v1/`
**Auth:** email + password login → JWT (see "Auth reality" above)
**Validate:** submit container → `reportId`; **export:** poll `reportId` until the PDF report is ready (see backoff schedule above)

Full API schema / domain background: see the Obsidian note "07_SEMODIA_MTP_API" in the Second Brain below. Treat the code (`ISemodiaAuthClient`, `ISemodiaMtpClient`, `SemodiaAuthClient`, `SemodiaMtpClient`) as the source of truth over older written specs when they disagree — this API has changed shape at least twice (see `docs/2026-07-08-jwt-billing-auth-bug-report.md` and the `git log` around the JWT rewrite).

## Second Brain (Obsidian Vault)

The primary knowledge base for this project lives in an Obsidian vault. Always read from here when you need domain, architecture, API, or implementation context beyond what's in this file or `docs/`.

**Vault path:**
Windows: `C:\Obsidian\Obsidian`
MacOS: `~/Obsidian/Obsidian`

**Start with** `00_INDEX.md` for navigation. Key entry points:

| Note | When to read it |
|---|---|
| `Using the PluginGenerator.md` | Scaffolding a new AML Editor plugin project |
| `08_MTP_PLUGIN_IMPLEMENTATION.md` | Production architecture blueprint (components, workflow, async commands) |
| `04_PLUGIN_DEVELOPMENT_GUIDE.md` | Step-by-step: project setup, NuGet packages, docked view, packaging |
| `Semodia MTP Verification API.md` | API quick reference (endpoints, DTOs) |
| `07_SEMODIA_MTP_API.md` | Full API reference with C# client examples |
| `03_AMLEDITOR_ARCHITECTURE.md` | Plugin loading, contract interfaces, editor callbacks |
| `09_DEVELOPMENT_ENVIRONMENT.md` | Sandbox debugging, build checklist, test matrix |

## Planning workflow (superpowers)

Non-trivial features go through `superpowers:brainstorming` → `superpowers:writing-plans` before implementation; the resulting specs and plans live in `docs/superpowers/specs/` and `docs/superpowers/plans/` (dated filenames). Check these before assuming a feature's design intent isn't documented anywhere — e.g. the JWT auth migration and the open-in-editor feature both have a spec + plan pair there. `.superpowers/sdd/` holds task briefs/reports from a specific past session, not a directory to write conclusions from.

## Manual Sandbox Testing

There is no automated test coverage for the WPF shell — `docs/MANUAL_TEST.md` is the checklist and must be run by hand on Windows after shell/auth/validation changes.

- **Lives outside this repo:** a local clone of [AutomationML/AMLEditorPlugin](https://github.com/AutomationML/AMLEditorPlugin) (present alongside this repo at `../AMLEditorPlugin` if checked out under the same parent). The V8 sandbox project is `PlugInDevelopment_V8\Aml.Editor.Plugin.Sandbox\`; a prebuilt exe already exists at `PlugInDevelopment_V8\build\Debug\net8.0-windows\Aml.Editor.Plugin.Sandbox.exe` (run it directly, or open the `.sln` in VS 2022 to rebuild). Keep it separate from this repo — it's third-party SDK/example code with its own git history, reusable across other AML plugins.
- **This sandbox build has no "Plugin Manager" UI** (that only exists in the real editor). The gear icon top-right opens a *folder* picker — pick the plugin's `bin\Debug` output folder and it loads immediately (recursively finds the `.nupkg`, then the matching `.dll` alongside it — no separate Update/Install step). Load errors surface as a `MessageBox`. A loaded plugin appears under a "PlugIns" menu; if it doesn't auto-dock, activate it from there.

## Installing the Plugin (real AML Editor)

Place the `.nupkg` in the AML Editor's configured plugin source directory (PlugIn menu → Plugin Manager → Settings → add source path). Editor discovers it on next launch.
