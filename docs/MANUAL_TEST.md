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
- [ ] Sign in via Settings with a test email/password → close dialog → reopen Settings → both fields are pre-filled with the values just entered.
- [ ] Fully restart the sandbox host → reopen Settings → still pre-filled (proves persistence via Credential Manager survives process restart, not just in-memory VM state).
- [ ] Click "Clear / Sign out" → both fields empty immediately in the open dialog, button becomes disabled, status text shows "Signed out."; close and reopen Settings → still empty, button still disabled.
- [ ] After Clear, pick a container and click Validate → fails with "No Semodia login configured. Open Settings to sign in." (proves both the stored credential and the in-memory cached JWT were cleared — this is the existing `AuthenticationException` message from `ValidationOrchestrator.EnsureTokenAsync`).
- [ ] Confirm via Control Panel → Credential Manager → Windows Credentials that the `Aml.Editor.Plugin.MtpVerification` entry is gone after Clear, and reappears after signing in again.
- [ ] Open MTP… → pick a real .mtp → context line shows module + CAEX + aspect count, and the embedded AML opens in the editor's own document view.
- [ ] With an unsaved change in the currently-open editor document, Open MTP… on a different container → the host prompts to save; cancelling that prompt still leaves the plugin's context line/Validate flow intact (status line shows the "(Editor: cancelled)" suffix).
- [ ] Validate → status cycles to "Running preflight and validating…", then either:
  - a PDF opens automatically in the default viewer and status shows "Report saved to: <path>", or
  - (on a free-plan account) the same, with " (redacted — free plan)." appended to the status.
- [ ] If the report isn't ready within ~30 seconds, status shows "Report <id> submitted but not ready yet — click Validate again shortly." — clicking Validate again eventually opens the PDF.
- [ ] Click Validate then Cancel → status "Validation cancelled.", no exception.
- [ ] Open a corrupt/non-zip file → friendly "Could not read container" message, editor stable.
- [ ] Open a valid zip without an .aml → validation still attempts (preflight warns, non-blocking).
- [ ] About command → window opens centred on the editor, blue MahApps title bar with plugin icon and minimize/maximize/close buttons, mint body, bold "About the Semodia MTP Verification Plugin" heading.
- [ ] "Version 1.0.3" in the About window matches `<Version>` in `Aml.Editor.Plugin.MtpVerification.csproj`.
- [ ] All About sections present in order: MTP explainer, Design and Implementation by / Supervisor (two columns), open source packages, AutomationML packages, API services, TERMS AND CONDITIONS, "Visit …" links, gray copyright lines.
- [ ] Click a project-URL link and a `MIT` license link → each opens in the default browser; About window stays open, no Win32Exception dialog.
- [ ] Toggle dark theme → the About title bar follows the theme; all body text stays dark on the mint background and readable (this is the failure mode already recorded above for the Settings dialog — check it explicitly). Also hover the CLOSE button and scroll the body: the button label stays readable (no near-black-on-dark-grey), and the scrollbar is not a dark bar on the mint background.
- [ ] Resize About smaller → body scrolls, CLOSE button stays pinned bottom-right, no horizontal scrollbar.
- [ ] Open About on a 1366×768 or 125%-scaled display → the whole window including the title bar is on-screen and the CLOSE button is reachable without resizing.
- [ ] CLOSE button and the title bar's × both dismiss the window; the docked panel is still usable afterwards.
