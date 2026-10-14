# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.1] - 2026-08-21

### Changed

- Build now emits an XML documentation file next to the assembly and inside the package, so the
  `///` comments reach consumers and IntelliSense. The switch also enables `IDE0005`, so an unused
  `using` fails the build from now on.
- **Every public and protected member under `src/` is now documented**, and `CS1591` is enforced
  there — an undocumented new member fails the build. Test projects are exempt from `CS1591` only
  (xUnit method names are already full sentences); they keep the documentation file, and so
  `IDE0005`, switched on.
- Restore is pinned with `packages.lock.json` (`RestorePackagesWithLockFile`), so the transitive
  graph that `Directory.Packages.props` never names is locked rather than re-resolved per machine.
- Added a repository `nuget.config` that clears inherited feeds, restores from nuget.org only, and
  declares package source mapping.
- `global.json` now pins .NET SDK **10.0.400** (was 10.0.302, which is no longer installed). The
  `rollForward: latestFeature` policy is unchanged, so the pin still resolves to the highest 10.0.x
  feature band — it is what let the 10.0.302 → 10.0.400 swap go unnoticed. Switch to `latestPatch`
  if a new feature band should fail the build until it is adopted deliberately.

### Fixed

- Corrected the analyzer-policy comment in `Directory.Build.props`. It claimed style (`IDE*`) and
  analyzer (`CA*`) rules "do not fail the build"; `TreatWarningsAsErrors` in fact escalates both to
  errors, verified by planting a `CA2200` and an `IDE0059` violation.
- The shared `HttpClient` now uses a `SocketsHttpHandler` with a two-minute
  `PooledConnectionLifetime`, so a long-lived editor session re-resolves DNS instead of pinning the
  Semodia endpoint's address for the life of the process.

## [1.0.0] - 2026-08-18

### Added

- "Open MTP file" command that reads an MTP/AMLX container or a bare `.aml` file, extracts the embedded AML, and loads it into the editor's own document view
- Email + password sign-in to the Semodia MTP Platform, with the resulting JWT cached for the session and credentials stored via Windows Credential Manager
- "Validate" command that submits the open container for validation and polls for the generated PDF report with a fixed backoff schedule
- Local preflight checks (file exists, non-empty, valid ZIP, contains an `.aml` entry) that run before any network call
- Onboarding window shown on first activation, and a settings window for behaviour options
- Theming that follows the host editor's MahApps/ControlzEx theme
