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

## Documentation comments — mandatory under `src/`

Every public and protected member under `src/` carries an XML documentation comment, and the build
enforces it: `GenerateDocumentationFile` is on and `TreatWarningsAsErrors` turns `CS1591` (missing
comment on a publicly visible member) into an error. An undocumented new member fails the build.

- Use `/// <inheritdoc />` on interface implementations and overrides rather than restating the
  contract in two places.
- Document what the member is *for*, not what its signature already says. `<param>` on a value that
  needs a caveat, `<returns>` where the meaning is not obvious from the name, `<exception>` where a
  caller has to handle something.
- Document every parameter or none — a partial `<param>` set is `CS1573`, which is also an error.
- The comment body is XML: write `&amp;` for `&`, and make sure every `cref` resolves (a name in
  another namespace needs qualifying).

Test projects are exempt from `CS1591` only — xUnit method names are already full sentences, and
documenting each `[Fact]` would add noise. They keep the documentation file switched on, so
`IDE0005` (unused `using`) still applies to them.

## Build and test commands

```
dotnet build src/Aml.Editor.Plugin.MtpVerification -c Release
dotnet test tests/Aml.Editor.Plugin.MtpVerification.Core.Tests
```
