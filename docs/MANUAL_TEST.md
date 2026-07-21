# MTP Verification — Manual Sandbox Test

## Setup
1. `dotnet pack src/Aml.Editor.Plugin.MtpVerification -c Debug`
2. Launch AmlEditorPlugInSandbox (V8 SDK).
3. Plugin Manager → Settings → add the build output folder as a plugin source → Update → Install.

## Checks
- [ ] Plugin appears; activating docks the panel to the right; header reads "MTP Verification".
- [ ] No exceptions in the VS Output window on load.
- [ ] Toggle dark/light theme → text and borders stay readable.
- [ ] Settings → enter a valid Semodia account email + password → status shows "Signed in — <plan name> plan."
- [ ] Settings → enter an invalid email/password → status shows "Sign-in failed: ..."
- [ ] Open MTP… → pick a real .mtp → context line shows module + CAEX + aspect count, and the embedded AML opens in the editor's own document view.
- [ ] With an unsaved change in the currently-open editor document, Open MTP… on a different container → the host prompts to save; cancelling that prompt still leaves the plugin's context line/Validate flow intact (status line shows the "(Editor: cancelled)" suffix).
- [ ] Validate → status cycles to "Running preflight and validating…", then either:
  - a PDF opens automatically in the default viewer and status shows "Report saved to: <path>", or
  - (on a free-plan account) the same, with " (redacted — free plan)." appended to the status.
- [ ] If the report isn't ready within ~30 seconds, status shows "Report <id> submitted but not ready yet — click Validate again shortly." — clicking Validate again eventually opens the PDF.
- [ ] Click Validate then Cancel → status "Validation cancelled.", no exception.
- [ ] Open a corrupt/non-zip file → friendly "Could not read container" message, editor stable.
- [ ] Open a valid zip without an .aml → validation still attempts (preflight warns, non-blocking).
