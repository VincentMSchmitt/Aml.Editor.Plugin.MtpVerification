# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

**`Aml.Editor.Plugin.MtpVerification`** — an AutomationML (AML) Editor plugin that validates the currently open MTP/AML container against the Semodia MTP Platform REST API and, on success, shows the report and opens the embedded AML file in the editor's own document view.

## Environment: WSL + Windows

Development happens **in WSL**, but the WPF plugin project is Windows-only (`net8.0-windows7.0`) and can only be built/run with a Windows .NET SDK — `dotnet` on the WSL `$PATH` (if present at all) is the Linux SDK and **cannot** build or restore this project. Practical implications:

- The `.Core` project (`net8.0`, no WPF) is genuinely cross-platform — if a Linux/WSL `dotnet` SDK is installed, its build/tests can run directly in WSL.
- To build/pack/run the WPF project (`src/Aml.Editor.Plugin.MtpVerification`) or the sandbox host, invoke the **Windows** `dotnet.exe`/MSBuild from WSL (e.g. `dotnet.exe build ...`), or hand off to a Windows session — Core built/tested cross-platform, WPF shell finished on Windows.
- `git` in this checkout needs `-c safe.directory='*'` (or a configured `safe.directory` entry) when invoked from WSL against the Windows-mounted path — dubious-ownership check triggers on the `/mnt/c` mount.

## Repo Layout

Two-project split, deliberately kept separate:

| Project | TFM | Purpose |
|---|---|---|
| `src/Aml.Editor.Plugin.MtpVerification.Core` | `net8.0` | Pure logic: DTOs, HTTP clients, orchestration. No WPF/UI, no editor contract references. Cross-platform buildable/testable. |
| `src/Aml.Editor.Plugin.MtpVerification` | `net8.0-windows7.0`, WPF | The actual plugin shell: view, view model, credential storage, theming. References Core as a `ProjectReference` and bundles its DLL into the `.nupkg` (Core is never published as its own package). |
| `tests/Aml.Editor.Plugin.MtpVerification.Core.Tests` | `net8.0` | xUnit tests for Core only — the WPF shell is untested (UI glue, exercised via manual sandbox testing instead). |

Root-level `LICENSE`, `README.md`, `CHANGELOG.md`, `CONTRIBUTING.md` carry the standard repository documentation; `docs/known-gaps.md` and `docs/manual-test.md` hold the project-specific record (see below).

## Build & Test

```
dotnet build Aml.Editor.Plugin.MtpVerification.sln -c Release
dotnet test tests/Aml.Editor.Plugin.MtpVerification.Core.Tests
dotnet test tests/Aml.Editor.Plugin.MtpVerification.Core.Tests --filter "FullyQualifiedName~ValidationOrchestratorTests"
dotnet build src/Aml.Editor.Plugin.MtpVerification -c Release   # GeneratePackageOnBuild is on, so this also packs
```

**Always build the plugin as `Release`.** `Release` is the only configuration whose output should ever
reach the shared `Plugins/` folder, because that folder is what the AML Editor's plugin source
directory points at: a `Debug` build sitting beside a `Release` one gives the Plugin Manager two
packages of the same plugin to choose between, and installing the wrong one means manually testing a
build you did not mean to test. There should be no `Plugins/Aml.Editor.Plugin.MtpVerification/Debug/`
folder — if one reappears, a build was run without `-c Release`; delete it rather than leaving it for
the editor to find, and delete superseded `.nupkg`s for the same reason. This is a workspace-wide
convention shared with the sibling MTP Control plugin — see the workspace-root `CLAUDE.md`.

`GeneratePackageOnBuild` is on, so a build already packs; `dotnet pack` on its own does **not** build first, and fails with `NU5026` on a tree that has never been built — build once, then pack.

**Where the plugin build output goes.** The plugin project (only that one — `.Core` and the tests keep their default `bin/obj`) writes its DLL, `deps.json` and bundled dependency DLLs into a shared folder at the **workspace root**, one level above this repo:

```
../Plugins/Aml.Editor.Plugin.MtpVerification/Release/net8.0-windows7.0/
```

i.e. `C:\Dev\AMLEditor Plugins\Plugins\Aml.Editor.Plugin.MtpVerification\Release\net8.0-windows7.0\`.

**Exception — the `.nupkg` goes flat into `../Plugins/`**, not into the subfolder above. The real editor's Plugin Manager reads a folder source as a NuGet local feed, and NuGet only finds packages at the feed's top level (or in `<id>\<version>\` folders) — it does **not** search recursively. Verified 2026-10-12: with `<workspace>\Plugins` as the source, packages under `<Project>\Release\<tfm>\` were not listed at all. `PackageOutputPath` in `Directory.Build.targets` therefore points at `<workspace>\Plugins\` itself, so one source lists this plugin and its siblings together.

The reason is the host: the AML Editor's plugin source directory and the sandbox's folder picker are aimed at one path — `<workspace>\Plugins` — and pick up **both** this plugin and the sibling MTP Control plugin, which writes into the same tree under its own project name. The sandbox's folder picker searches recursively for DLLs, so the per-project subfolder costs nothing and keeps the two plugins' bundled dependency sets from overwriting each other. Because the output lands outside the repo, nothing here needs a `.gitignore` entry for it.

The path is **not** set in the `.csproj`: `BaseOutputPath` lives in this repo's `Directory.Build.props`, `PackageOutputPath` in `Directory.Build.targets` (flat `<workspace>\Plugins\`, see above). Both are anchored on `$(MSBuildThisFileDirectory)` (three `..` segments: `src\<Project>` → repo root → workspace root) — deliberately **not** `$(SolutionDir)`, which is empty whenever MSBuild is driven by the `.csproj` instead of the `.sln` and would silently relocate the output to a project-relative `build\Plugins\...`. Building via the `.sln` and building the `.csproj` directly land in exactly the same folder.

Package versions are centrally managed in `Directory.Packages.props` (`ManagePackageVersionsCentrally=true`) — add or bump a `<PackageVersion>` there, not a version attribute on the `<PackageReference>` in the `.csproj`.

On Windows, `docs/manual-test.md` has the end-to-end sandbox checklist (sign-in, open container, validate, cancel, corrupt-file handling) — run it after any change touching the WPF shell, auth flow, or validation pipeline; there is no automated coverage for that layer.

## Plugin Versioning

Bump `<Version>` in `src/Aml.Editor.Plugin.MtpVerification/Aml.Editor.Plugin.MtpVerification.csproj` on **every** change that produces a new package. This is required, not optional: the AML Editor only picks up a plugin when its package version changes. Reinstall a rebuilt package under the version that is already installed and the editor keeps serving the *previous* build — the sandbox/editor test then silently exercises a stale DLL and the change looks like it did nothing.

Semantic versioning:

| Part | Bump it for |
|---|---|
| Patch | Bug fixes and internal refactors — no user-visible behaviour change |
| Minor | New features or changed behaviour that stays backwards compatible |
| Major | Breaking changes to the plugin's contract surface or to the user-visible workflow |

The `.csproj` is the **only** place to edit — the version is not duplicated anywhere. `PluginVersion.cs` reads `AssemblyInformationalVersionAttribute` off the executing assembly at runtime (trimming the SDK's `+<git sha>` build-metadata suffix), and both `AboutWindow.xaml.cs` and `OnboardingWindow.xaml.cs` assign `PluginVersion.Current` into their `VersionRun`; no XAML or code carries a version literal. `.Core` and the test project are not packaged separately (see the packaging rules below), so they have no version to bump.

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

Auth is **email + password → JWT**, not an API key. `ISemodiaAuthClient.LoginAsync(email, password)` returns a JWT; `GetPlanNameAsync(jwt)` returns the account's plan name (a name containing "free" is treated as the redacted-report tier). Base URL is `https://api.mtp.semodia.com/v1/` (set as a static `HttpClient.BaseAddress` in `MtpVerificationPlugin.cs` — v1, not v2; this was corrected after an earlier version pointed at `/v2`). Credentials are persisted client-side via `WindowsCredentialManagerStore` (P/Invoke to `advapi32.dll`'s `CredWriteW`/`CredReadW`/`CredDeleteW`, storing a `CRED_TYPE_GENERIC` entry under the target name `Aml.Editor.Plugin.MtpVerification`, visible in Control Panel → Credential Manager) — this only works on Windows, which is one reason `ICredentialStore` is implemented outside Core.

### Container reading (`MtpContainerReader`, Core)

MTP/AMLX containers are ZIPs. `FindAmlEntry` picks the `.aml` entry, preferring one with "manifest" in its name if there are multiple. `Read()` parses it with `Aml.Engine.CAEX.CAEXDocument` to pull module name / CAEX schema version / aspect count for the context line. `ExtractEmbeddedAml()` copies the same entry out to a temp file so it can be handed to the editor's own document view — see "Open in editor" below.

### Flow control (`MtpPluginController`, Core)

`MtpPluginController` owns the plugin's whole flow — activation, auto-login, the remembered container, open, and validate — deliberately free of WPF so it can be unit-tested without a window. Every user-facing effect (pickers, dialogs, progress, launching files, opening the plugin's own windows) goes through the `IPluginUi` boundary; the WPF shell's `WpfPluginUi` is the only implementation, `MtpVerificationPlugin` wires it up, and tests use a fake. `IPluginUi` also exposes `IProgressSink` for reporting status during `RunWithProgress`. Menu-command enablement (`CanOpen`, `CanValidate`) is driven off `IsActive`/`IsLoggedIn`/a remembered container and pushed to the shell via the controller's `StateChanged` event — see "Container lifecycle" below for `CanValidate`'s extra gate.

Persisted plugin state lives in `PluginSettings` (Core), read/written by `JsonPluginSettingsStore` at `%APPDATA%\Aml.Editor.Plugin.MtpVerification\settings.json`. Two fields: `DontShowOnboardingAgain` (default `false` — the onboarding window opens on every activation until the user checks its own "Don't show this again" checkbox; there is deliberately no menu command to reopen it once suppressed, and no other trigger) and `OpenPdfAfterSave` (the one remaining Behaviour checkbox in Settings, default `true`). This is separate from `ICredentialStore`, which holds the Semodia login, not plugin behaviour.

### Container lifecycle and `CanValidate`

`_containerPath` (private, in-memory only — never persisted) is the single source of truth for "the file Validate will submit next." `CanValidate` requires it to be non-null in addition to `IsActive`/`IsLoggedIn`, so **Validate is disabled until a container has been opened** — it never picks a file itself. The only way to set it is the explicit `Open MTP file` command (`OpenContainer()` → `PickAndRememberContainer()`, gated by local preflight plus a real parse of the embedded/bare AML) or passively adopting a bare `.aml` the user opened directly via the editor's own File > Open (`OnEditorDocumentChanged` → `TryAdoptDirectAmlFile`). It's cleared on deactivation, on the editor's document-closed callback, or when the editor switches to something unrecognized. Every mutation site calls `RaiseStateChanged()` so the menu's `CanExecuteChanged` stays in sync — if you add a new place that sets or clears `_containerPath`, raise it there too.

### Open-in-editor flow

On a successful `OpenContainer()`, the controller extracts the embedded `.aml` to a temp file and unconditionally calls `IPluginUi.OpenInEditor(amlPath)`, which the WPF shell implements by calling `this.OpenCAEXFile(...)` (from `IEditorCommanding`, contract 4.3.0) to load it into the editor's own document view. The call is reached from the `Open MTP file` menu command (there is no docked-panel button anymore). `OpenInEditor` returns an `EditorOpenResult` (`Opened` / `Cancelled` / `Failed(reason)`); the controller shows an error only on `Failed`, and treats `Cancelled` — the user declining the host's save prompt — as a normal outcome. This is a comparatively recent addition — check git history before assuming older behavior. There used to be an `OpenAmlInEditor` setting gating an implicit picker inside `ValidateAsync`; both were removed once Validate stopped being able to open files itself.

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

`MtpVerificationPlugin : PluginBase, IEditorCommanding, ISupportsThemes` — no docked view; the plugin is a set of menu commands plus its own windows (onboarding, settings, progress, about):
- `PluginBase` (from `Aml.Editor.Plugin.Base`) — base class for a view-less plugin; exposes the `commands` collection the menu is built from, `DisplayName`, `PackageName`, and the Activate/Terminate lifecycle. See the SDK's `Aml.Editor.Plugin.Window` example for the same shape.
- `ISupportsThemes.OnThemeChanged(ApplicationTheme)` — re-applies the current MahApps/ControlzEx theme (`ControlzEx.Theming.ThemeManager`) to whichever of the plugin's own windows are currently open.
- `IEditorCommanding` — `this.OpenCAEXFile(path, out args)` to load a file into the editor's own document view; `args.Cancelled` reflects the user declining an unsaved-changes prompt.

## Semodia MTP Verification API

**Base URL:** `https://api.mtp.semodia.com/v1/`
**Auth:** email + password login → JWT (see "Auth reality" above)
**Validate:** submit container → `reportId`; **export:** poll `reportId` until the PDF report is ready (see backoff schedule above)

Full API schema / domain background: see the Obsidian note `Semodia MTP API` (in `01 - Projects/AMLEditor Plugin - MTP Verification/`) in the Second Brain below. Treat the code (`ISemodiaAuthClient`, `ISemodiaMtpClient`, `SemodiaAuthClient`, `SemodiaMtpClient`) as the source of truth over older written specs when they disagree — this API has changed shape at least twice (see the `git log` around the JWT rewrite).

## Second Brain (Obsidian Vault)

The primary knowledge base for this project lives in an Obsidian vault. Always read from here when you need domain, architecture, API, or implementation context beyond what's in this file or `docs/`.

**Vault path:**
Windows: `C:\Obsidian\Obsidian`
MacOS: `~/Obsidian/Obsidian`

The vault is organised by [PARA](https://fortelabs.com/blog/para/); there is **no** vault-wide root index — each folder is self-indexing. **Start with** `01 - Projects/AMLEditor Plugin - MTP Verification/INDEX.md`, this project's navigation hub (Getting Started path, File Map, reading order, implementation baseline).

Project-specific notes — `01 - Projects/AMLEditor Plugin - MTP Verification/`:

| Note | When to read it |
|---|---|
| `INDEX.md` | Navigation hub — start here |
| `MTP Plugin Implementation.md` | As-built architecture: Core/WPF split, `ValidationOrchestrator` pipeline, open-in-editor, exception mapping |
| `Semodia MTP API.md` | The endpoints/DTOs this plugin calls — JWT auth, validate, export, full `/v1` table |
| `Development Environment.md` | Building/testing/packing *this repo* — the WSL + Windows split and `dotnet` commands |
| `Testing Strategy.md` | The Core xUnit suite and the manual sandbox test protocol |
| `JWT Auth Bug 2026-07-08.md` | Background on the (resolved) JWT gateway auth issue |

General AML Editor plugin knowledge — `02 - Areas/AMLEditor/`:

| Note | When to read it |
|---|---|
| `AMLEditor Plugin Development Guide.md` | Step-by-step: project setup, NuGet packages, docked view, packaging |
| `AMLEditor Architecture.md` | Plugin loading (`AssemblyLoadContext`), contract interfaces, editor callbacks |
| `AMLEditor Plugin Contract Reference.md` | Full interface catalogue, incl. the `IsReactive` callback-gating trap |
| `AMLEditor Plugin Integration Patterns.md` | Docked / toolbar / multi-view / reactive patterns |
| `AMLEditor Plugin Dev Environment.md` | The *general* plugin toolchain (vs. this repo's own build split above) |
| `AMLEditor Plugin Testing.md` | Sandbox-based testing approach |
| `AMLEditor UI Design Language.md` | WPF/MahApps/Aml.Skins theming and XAML conventions |
| `AMLEditor SDK Examples.md` | The V8 example projects to copy from |

> [!note] Note names changed in the PARA reorganisation
> These notes were previously numbered (`00_INDEX.md`, `04_PLUGIN_DEVELOPMENT_GUIDE.md`, `07_SEMODIA_MTP_API.md`, …). Those filenames no longer exist — search by title or alias rather than by the old numbers. The project folder was also renamed from `Semodia MTP` to `AMLEditor Plugin - MTP Verification` on 2026-08-07.

## Manual Sandbox Testing

There is no automated test coverage for the WPF shell — `docs/manual-test.md` is the checklist and must be run by hand on Windows after shell/auth/validation changes.

- **Lives outside this repo:** a static reference snapshot of [AutomationML/AMLEditorPlugin](https://github.com/AutomationML/AMLEditorPlugin) at `../References/AML Foundation/Aml.Editor.Plugin.Sdk` (see that folder's `CLAUDE.md`). The V8 sandbox project is `PlugInDevelopment_V8\Aml.Editor.Plugin.Sandbox\`; a prebuilt exe already exists at `PlugInDevelopment_V8\Aml.Editor.Plugin.Sandbox\build\Debug\net8.0-windows\Aml.Editor.Plugin.Sandbox.exe` — run it directly. If it's missing or stale, rebuild with `dotnet build Aml.Editor.Plugin.Sandbox.csproj` from that project's folder; its `.sln` was removed during `References/` cleanup (the snapshot has no `.git`/`.sln`/signing-key files, it's read-only reference material), but the bare `.csproj` builds fine.
- **This sandbox build has no "Plugin Manager" UI** (that only exists in the real editor). The gear icon top-right opens a *folder* picker — pick `..\Plugins\` (the workspace-level folder, which loads this plugin and the sibling MTP Control plugin together) or `..\Plugins\Aml.Editor.Plugin.MtpVerification\Release\net8.0-windows7.0\` for this one alone (see Build & Test), and it loads immediately (recursively finds the `.nupkg`, then the matching `.dll` alongside it — no separate Update/Install step). Load errors surface as a `MessageBox`. A loaded plugin appears under a "PlugIns" menu — nothing docks; every command, including Activate, is invoked from that menu.

Deliberately deferred review findings — including a known race between Open and a running validation — are recorded in `docs/known-gaps.md`; check it before assuming a rough edge is undiscovered.

## Installing the Plugin (real AML Editor)

Place the `.nupkg` in the AML Editor's configured plugin source directory (PlugIn menu → Plugin Manager → Settings → add source path). Editor discovers it on next launch.
