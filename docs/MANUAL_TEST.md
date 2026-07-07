# MTP Verification — Manual Sandbox Test

## Setup
1. `dotnet pack src/Aml.Editor.Plugin.MtpVerification -c Debug`
2. Launch AmlEditorPlugInSandbox (V8 SDK).
3. Plugin Manager → Settings → add the build output folder as a plugin source → Update → Install.

## Checks
- [ ] Plugin appears; activating docks the panel to the right; header reads "MTP Verification".
- [ ] No exceptions in the VS Output window on load.
- [ ] Toggle dark/light theme → text, grid, borders, and severity chips stay readable.
- [ ] Settings → paste a valid Semodia key → status shows "API key verified."
- [ ] Settings → paste an invalid key → status shows "API key rejected by server."
- [ ] Open MTP… → pick a real .mtp → context line shows module + CAEX + aspect count.
- [ ] Validate → status cycles to "Running preflight and validating…" then a findings summary.
- [ ] Violation rows render with correct per-severity colors and Rule/Object/Message columns.
- [ ] Click Validate then Cancel → status "Validation cancelled.", no exception.
- [ ] Open a corrupt/non-zip file → friendly "Could not read container" message, editor stable.
- [ ] Open a valid zip without an .aml → validation still attempts (preflight warns, non-blocking).
