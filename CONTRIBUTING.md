# Contributing

This is a local-only repository (no remote, no CI). These are the conventions the codebase already follows; keep following them.

## Commit messages

Use [Conventional Commits](https://www.conventionalcommits.org/):

```
<type>(<scope>): <description>
```

- **Imperative mood** — "add", not "added" or "adds"
- **No trailing period** on the header
- **Header ≤ 72 characters**
- `<scope>` is optional but encouraged when the change is confined to one area (e.g. `feat(auth): ...`, `fix(containers): ...`)

Common types:

| Type | Use for |
|---|---|
| `feat` | A new feature |
| `fix` | A bug fix |
| `docs` | Documentation only |
| `style` | Formatting, whitespace — no code meaning change |
| `refactor` | Code change that neither fixes a bug nor adds a feature |
| `perf` | A performance improvement |
| `test` | Adding or correcting tests |
| `build` | Build system, packaging, or dependency changes |
| `chore` | Everything else that doesn't touch `src/` or `tests/` |

## Version bumping — mandatory

Every change that produces a new package **must** bump `<Version>` in `src/Aml.Editor.Plugin.MtpVerification/Aml.Editor.Plugin.MtpVerification.csproj`.

This is not optional: the AML Editor only picks up a plugin when its package version changes. Reinstalling a rebuilt package under an unchanged version leaves the editor serving the previous build, so manual testing would silently run a stale DLL.

- **Patch** — bug fixes and internal refactors, no user-visible behaviour change
- **Minor** — new features or behaviour changes that stay backwards compatible
- **Major** — breaking changes to the plugin's contract surface or user-visible workflow

## Build — `Release` only

Always build the plugin as `Release`:

```
dotnet build src/Aml.Editor.Plugin.MtpVerification -c Release
```

`Release` is the only configuration whose output belongs in the shared `Plugins/` folder, because that folder is what the AML Editor's plugin source directory points at. A `Debug` build sitting beside a `Release` one gives the Plugin Manager two packages of the same plugin to choose between, and installing the wrong one means testing a build you did not mean to test. There should be no `Plugins/Aml.Editor.Plugin.MtpVerification/Debug/` folder — if one reappears, a build was run without `-c Release`; delete it rather than leaving it for the editor to find.

## Build and test commands

```
dotnet build src/Aml.Editor.Plugin.MtpVerification -c Release
dotnet test tests/Aml.Editor.Plugin.MtpVerification.Core.Tests
```
