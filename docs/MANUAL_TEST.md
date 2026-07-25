# MTP Verification — Manual Sandbox Test

## Setup
1. `dotnet pack src/Aml.Editor.Plugin.MtpVerification -c Debug`
2. Launch AmlEditorPlugInSandbox (V8 SDK).
3. Plugin Manager → Settings → add the build output folder as a plugin source → Update → Install.

## Checks
- [x] Plugin appears; activating docks the panel to the right; header reads "MTP Verification".
- [x] No exceptions in the VS Output window on load.
- [ ] Toggle dark/light theme → text and borders stay readable.
--> Fixed 2026-07-26: the Settings dialog is now a themed MetroWindow. Re-verify with the Settings items below.
- [ ] Settings in dark mode → both field labels ("Semodia account email:", "Password:") are legible; switch to light and confirm they follow the theme too.
- [ ] Settings dialog chrome → title bar, background and buttons match the editor theme in both light and dark; the buttons look host-styled, not hand-painted.
- [ ] Sign in is disabled with an empty email, with an email that has no "@", and with an empty password; it enables as soon as both fields are usable.
- [ ] Wrong password → the dialog stays open and shows a red "Sign-in failed: invalid email or password."; the message is readable in both themes.
- [ ] Correct credentials → the dialog stays open and shows a green "Signed in — <plan name> plan."; the panel behind shows the same wording.
- [ ] Password field → the MahApps reveal (eye) button appears at its right edge; holding it shows the password in clear text and releasing re-masks it. Check the button is visible and correctly themed in **both** light and dark.
- [ ] Forget Account → both fields empty, the button disables, "Signed out." appears inside the dialog.
- [ ] The title bar × closes the dialog. (Esc deliberately does nothing.)
- [x] Settings → enter a valid Semodia account email + password → status shows "Signed in — <plan name> plan."
- [x] Settings → enter an invalid email/password → status shows "Sign-in failed: ..."
- [x] Sign in via Settings with a test email/password → close dialog → reopen Settings → both fields are pre-filled with the values just entered.
- [x] Fully restart the sandbox host → reopen Settings → still pre-filled (proves persistence via Credential Manager survives process restart, not just in-memory VM state).
- [x] Click "Forget Account" → both fields empty immediately in the open dialog, button becomes disabled, status text shows "Signed out."; close and reopen Settings → still empty, button still disabled.
- [x] After Clear, pick a container and click Validate → fails with "No Semodia login configured. Open Settings to sign in." (proves both the stored credential and the in-memory cached JWT were cleared — this is the existing `AuthenticationException` message from `ValidationOrchestrator.EnsureTokenAsync`).
- [x] Confirm via Control Panel → Credential Manager → Windows Credentials that the `Aml.Editor.Plugin.MtpVerification` entry is gone after Clear, and reappears after signing in again.
- [x] Open MTP… → pick a real .mtp → context line shows module + CAEX + aspect count, and the embedded AML opens in the editor's own document view.
- [x] With an unsaved change in the currently-open editor document, Open MTP… on a different container → the host prompts to save; cancelling that prompt still leaves the plugin's context line/Validate flow intact (status line shows the "(Editor: cancelled)" suffix).
- [x] Validate → status cycles to "Running preflight and validating…", then either:
  - a PDF opens automatically in the default viewer and status shows "Report saved to: <path>", or
  - (on a free-plan account) the same, with " (redacted — free plan)." appended to the status.
- [x] If the report isn't ready within ~30 seconds, status shows "Report <id> submitted but not ready yet — click Validate again shortly." — clicking Validate again eventually opens the PDF.
- [x] Click Validate then Cancel → status "Validation cancelled.", no exception.
- [x] Open a corrupt/non-zip file → friendly "Could not read container" message, editor stable.
- [x] Status text colour → normal messages use the theme text colour, failures are red, successes are green; legible in both light and dark.
- [x] Settings dialog layout → Sign in and Forget Account sit in a right-aligned row, neither clipped.
- [x] Open a valid zip without an .aml → validation still attempts (preflight warns, non-blocking).
- [x] About command → window opens centred on the editor, MahApps title bar with plugin icon and minimize/maximize/close buttons, body background matching the editor theme, bold "About the Semodia MTP Verification Plugin" heading.
- [x] "Version 1.0.3" in the About window matches `<Version>` in `Aml.Editor.Plugin.MtpVerification.csproj`.
- [x] All About sections present in order: MTP explainer, Design and Implementation by / Supervisor (two columns), open source packages, AutomationML packages, API services, TERMS AND CONDITIONS, "Visit …" links, gray copyright lines.
- [x] Click a project-URL link and a `MIT` license link → each opens in the default browser; About window stays open, no Win32Exception dialog.
- [x] Toggle dark theme → the About window's body background and body text both follow the editor theme, not just the title bar; switch back to light and confirm it follows again. Check in **both** themes: the teal section headings, the grey footnote lines and the grey separator rules stay legible against the background (this is the first thing to check in dark mode), the accent-coloured links are clearly readable and still underlined, and the CLOSE button looks native — host-styled background, border and hover/pressed states, not a light-tinted button on a dark surface.
- [x] Resize About smaller → body scrolls, CLOSE button stays pinned bottom-right, no horizontal scrollbar.
- [x] Open About on a 1366×768 or 125%-scaled display → the whole window including the title bar is on-screen and the CLOSE button is reachable without resizing.
- [x] CLOSE button and the title bar's × both dismiss the window; the docked panel is still usable afterwards.
