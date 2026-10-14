# Aml.Editor.Plugin.MtpVerification

An AutomationML Editor plugin that opens MTP/AMLX containers and validates them against the Semodia MTP Platform cloud API.

## What is an MTP / PEA?

A Module Type Package (MTP) is a standardized description (VDI/VDE/NAMUR 2658) of a Process Equipment Assembly (PEA) — a self-contained process module such as a dosing or filtration skid — that lets it be integrated into a larger plant automatically. This plugin validates an MTP/AMLX container's conformance to that standard by submitting it to the Semodia MTP Platform and retrieving a PDF report.

## Features

- Opens MTP/AMLX (`.mtp`/`.amlx`) or bare `.aml` files and loads the embedded document into the editor's own document view
- Email + password sign-in to the Semodia MTP Platform, with the resulting JWT cached for the session and credentials stored via Windows Credential Manager
- Submits the open container for validation, polls for the generated PDF report, and offers to open it once ready
- Local preflight checks (file exists, non-empty, valid ZIP, contains an `.aml` entry) run before any network call
- Onboarding and settings windows; theming that follows the host editor's MahApps/ControlzEx theme

## Prerequisites

- .NET SDK 10.0.400 (pinned by `global.json`)
- AML Editor 6.4 or newer
- Windows (the plugin shell is WPF, `net8.0-windows7.0`)

## Build

```
dotnet build src/Aml.Editor.Plugin.MtpVerification -c Release
```

Always build `Release` — the AML Editor's plugin source directory is pointed at a shared output folder, and a `Debug` build sitting next to a `Release` one gives the Plugin Manager two packages of the same plugin to choose between.

## Install

Point the AML Editor's plugin source directory at the workspace-level `Plugins/` folder (one level above this repo). The build above writes the package to `Plugins/Aml.Editor.Plugin.MtpVerification/Release/net8.0-windows7.0/`, alongside the sibling MTP Control plugin's own output; the editor's plugin source directory needs to be set to `Plugins/` only once.

## Test

```
dotnet test tests/Aml.Editor.Plugin.MtpVerification.Core.Tests
```

The suite covers `Aml.Editor.Plugin.MtpVerification.Core` — container reading, local preflight, the Semodia auth and validation clients, and the validation orchestrator's pipeline and retry logic. The WPF shell itself has no automated coverage and is exercised through the manual checklist in `docs/manual-test.md`.

## Repository layout

```
src/Aml.Editor.Plugin.MtpVerification        WPF plugin shell (net8.0-windows7.0)
src/Aml.Editor.Plugin.MtpVerification.Core   Platform-agnostic logic: container reading,
                                              Semodia auth/validation clients, orchestration (net8.0)
tests/Aml.Editor.Plugin.MtpVerification.Core.Tests   xUnit tests for Core (net8.0)
docs/                                        Manual test checklist, known gaps, UML diagrams
```

Root convention files: `.editorconfig`, `.gitattributes`, `Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props`, `global.json`.

## Screenshots

<!-- None captured yet. -->

## License

MIT — see [LICENSE](LICENSE).
