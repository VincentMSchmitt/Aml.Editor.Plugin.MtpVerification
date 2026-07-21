# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

This repository contains work related to **AutomationML (AML) Editor plugins** for the modular process automation / MTP (Module Type Package) domain.

### What's here now

`Plugin Generator/` — compiled output of **`Aml.Editor.Plugin.PluginGenerator`** v1.0.0, a meta-plugin built by colleague researchers. It runs *inside* the AML Editor and generates the scaffolding (folder structure, project files, boilerplate code) for new AML Editor plugins. Source code for this plugin is not in this repo; only the compiled `.nupkg` and debug binaries are present.

### What's being built

A new plugin: **`Aml.Editor.Plugin.MtpVerification`** — validates the currently open AML/MTP file against the Semodia MTPlatform REST API and displays violations in a docked results panel inside the AML Editor.

## Plugin Technology Stack

- **Target:** AML Editor v6.4+ (uses .NET `AssemblyLoadContext`, not MEF)
- **Framework:** `net8.0-windows7.0` (WPF, Windows-only)
- **IDE:** Visual Studio 2022
- **Plugin contract:** `Aml.Editor.Plugin.Contract` NuGet package

### Dependency baseline (from PluginGenerator, keep ≥ these versions)

| Package | Version |
|---|---|
| `Aml.Editor.Plugin.Contract` | 4.2.0 (latest: 4.3.0) |
| `Aml.Engine` | 4.2.2 |
| `Aml.Engine.Services` | 4.2.0 |
| `Aml.Toolkit` | 5.2.0 |
| `Aml.Skins` | 2.1.1 |
| `MahApps.Metro` | 3.0.0-alpha0513 |
| `System.ComponentModel.Composition` | 10.0.5 |

## Plugin Architecture

All plugins in the V8 SDK pattern:
- Inherit from `PluginViewBase` and implement interface(s) from the contract
- **No MEF attributes** — the editor discovers them via `AssemblyLoadContext`
- MVVM: XAML view + ViewModel; `Aml.Engine` for document access
- Must set `<EnableDynamicLoading>true</EnableDynamicLoading>` in `.csproj`
- Must **not** include `Aml.*` or `System.*` runtime DLLs in the package (use `<ExcludeAssets>runtime</ExcludeAssets>`)
- The `{PluginName}.deps.json` **must** be present alongside the DLL in the plugin directory

### Key plugin interfaces

| Interface | Use |
|---|---|
| `IAMLEditorView` | Dockable panel; receives file path and selection changes |
| `ISupportsThemes` | Light/dark theme switch callback |
| `IToolBarIntegration` | Add buttons to the editor toolbar |
| `IEditorCommanding` | Invoke editor file operations |

### Critical callbacks

```csharp
void ChangeAMLFilePath(string filePath);  // called when active file changes
void PublishAutomationMLFileAndObject(string filePath, object selectedObject); // called on activation
```

## Semodia MTP Verification API

**Base URL:** `https://api.mtp.semodia.com/v2`  
**Auth:** `x-api-key` HTTP header  
**Validation endpoint:** `POST /v2/MtpValidator/validate` (multipart, `.aml` or `.mtp` file)  
**Response:** `ValidationResultDto` — includes per-part rule results, violation list, and summary statistics  
**Violation severity levels:** Information | Recommendation | Warning | Error | Critical

Full API schema: see Obsidian note "07_SEMODIA_MTP_API" in the Second Brain below.

## Second Brain (Obsidian Vault)

The primary knowledge base for this project lives in an Obsidian vault. Always read from here when you need domain, architecture, API, or implementation context — do not rely on CLAUDE.md alone.

**Vault path:**
The path depends on which operating system you are running currently, as I spread work over two machines.

Windows: `C:\Obsidian\Obsidian`
MacOS: `~/Obsidian/Obsidian`

**Start with** `00_INDEX.md` for navigation. Key entry points:

| Note | When to read it |
|---|---|
| `Using the PluginGenerator.md` | First step: scaffold the `Aml.Editor.Plugin.MtpVerification` project |
| `08_MTP_PLUGIN_IMPLEMENTATION.md` | Production architecture blueprint (components, workflow, async commands) |
| `04_PLUGIN_DEVELOPMENT_GUIDE.md` | Step-by-step: project setup, NuGet packages, docked view, packaging |
| `Semodia MTP Verification API.md` | API quick reference (endpoints, `ValidationResultDto`, `ViolationDto`) |
| `07_SEMODIA_MTP_API.md` | Full API reference with C# client examples |
| `03_AMLEDITOR_ARCHITECTURE.md` | Plugin loading, contract interfaces, editor callbacks |
| `09_DEVELOPMENT_ENVIRONMENT.md` | Sandbox debugging, build checklist, test matrix |

## Build & Test

```
dotnet build
dotnet pack   # produces .nupkg for distribution
```

Testing uses the **AmlEditorPlugInSandbox** — a lightweight WPF host that mimics the AML Editor, without touching the real AML Editor installation.

- **Lives outside this repo:** a local clone of [AutomationML/AMLEditorPlugin](https://github.com/AutomationML/AMLEditorPlugin) at `C:\Dev\SemodiaPlugin\AMLEditorPlugin`. The V8 sandbox project is `PlugInDevelopment_V8\Aml.Editor.Plugin.Sandbox\`; a prebuilt exe already exists at `PlugInDevelopment_V8\build\Debug\net8.0-windows\Aml.Editor.Plugin.Sandbox.exe` (run it directly, or open `PlugInDevelopment_V8\Aml.Editor.Plugin.Sandbox.sln` in VS 2022 to rebuild).
- Keep it separate from this repo — it's third-party SDK/example code with its own git history, reusable across other AML plugins.
- **This sandbox build has no "Plugin Manager" UI** (that only exists in the real editor). The gear icon top-right opens a *folder* picker — pick the plugin's `bin\Debug` output folder and it loads immediately (recursively finds the `.nupkg`, then the matching `.dll` alongside it — no separate Update/Install step). Load errors surface as a `MessageBox`. A loaded plugin appears under a "PlugIns" menu; if it doesn't auto-dock, activate it from there.

## Installing the Plugin

Place the `.nupkg` in the AML Editor's configured plugin source directory (PlugIn menu → Plugin Manager → Settings → add source path). Editor discovers it on next launch.

The German PDF `Plugin Generator/Anleitung_Plugin_Einbinden2.pdf` describes this installation process in detail.
