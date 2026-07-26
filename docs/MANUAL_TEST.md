# MTP Verification — Manual Sandbox Test

There is no automated coverage for the WPF shell (menu commands, windows, theming, activation).
Run this checklist by hand on Windows after any change touching the shell, activation, auth, or
the open/validate flows.

## Setup

1. `dotnet pack src/Aml.Editor.Plugin.MtpVerification -c Debug`
2. Launch `../AMLEditorPlugin/PlugInDevelopment_V8/build/Debug/net8.0-windows/Aml.Editor.Plugin.Sandbox.exe`
   (a prebuilt sandbox host; rebuild it from the `.sln` in VS 2022 if it's missing or stale).
3. This sandbox build has no "Plugin Manager" UI — the gear icon top-right opens a folder picker
   instead. Pick this plugin's `bin\Debug` output folder; it recursively finds the `.nupkg`, then
   the matching `.dll` alongside it, and loads immediately — no separate Update/Install step.
   Load errors surface as a `MessageBox`. A loaded plugin appears under a "PlugIns" menu.

Before the **first** run, delete `%APPDATA%\Aml.Editor.Plugin.MtpVerification\settings.json` so
default settings are exercised instead of whatever was left over from a previous session. Delete
it again any time you need to re-test the defaults.

## Checks

- [x] 1. The plugin loads with no docked panel and appears under the PlugIns menu.
- [x] 2. Before activation: only `About` is enabled. There is no `Show onboarding` menu command
      at all, activated or not — onboarding only ever opens automatically on activation (see #4).
- [ ] 3. On that auto-open, SETTINGS and CLOSE stay pinned at the bottom of the onboarding
      window when its content is scrolled and when the window is resized small, alongside a
      `Don't show this again` checkbox on the same bottom bar, left-aligned. Both hyperlinks in
      the body (the sign-up link and the `mtp.semodia.com/account` link) open the right page in
      the default browser.
- [ ] 4. Activate: onboarding opens with its real content, `Open MTP file` and `Settings` become
      enabled, `Validate` stays disabled. Deactivate and activate again → onboarding opens
      again, every time, unless `Don't show this again` was checked. Check it, close the
      window, deactivate, and activate once more → onboarding does not reopen. Uncheck it from
      a fresh activation (with the checkbox already showing checked) → it reopens on the next
      activation again.
- [x] 5. With valid credentials stored, activation enables `Validate` without any prompt, and
      opening Settings shows the current auth state immediately — green "Logged in." right
      away, updating in place to "Logged in — `<plan>` plan." once the plan name arrives.
      With no stored credentials, Settings shows "No account signed in." (neutral). With
      stored-but-wrong credentials, Settings shows the sign-in failure message in red. All
      three states also live-update while Settings is open (e.g. after using Sign in/Forget).
- [x] 6. With wrong credentials stored, activation shows the sign-in failure prompt; answering Yes opens Settings.
- [x] 7. Sign in through Settings → `Validate` becomes enabled.
- [x] 8. Both Behaviour checkboxes persist across an editor restart.
- [ ] 9. `Open MTP file` always opens the container's AML in the editor's document view and
      loads the container into memory, regardless of the `Open the MTP's AML in the AML
      Editor` toggle — the toggle only gates the *implicit* open Validate does when nothing
      is open yet (on → opens the embedded AML first, then validates; off → validates
      directly, no editor call). Opening a structurally valid container whose embedded `.aml`
      does not actually parse now shows an error box (mirroring the existing "not a real MTP
      file" and "no AML file present" error messages) instead of failing silently; any other
      exception shows a formatted `{ExceptionType}: {message}` error. None of these three
      error cases (or any other exception) load anything into memory.
- [x] 10. `Validate` with a container already open → no picker, progress window appears, save
      dialog follows, report is written. Selecting a bad file through Validate's picker is
      now rejected up front (same parse check as #9) and never reaches the Semodia server or
      the UI-breaking state that used to follow.
- [x] 11. `Validate` with nothing open → picker first, then the same flow. Opening a
      container, then closing it via the editor's own close (not this plugin), clears the
      remembered container — a subsequent Validate re-prompts instead of resubmitting the
      closed file. Opening an unrelated document directly in the editor while a container is
      remembered also clears it, *unless* that document is a real, parseable `.aml` file — in
      that case it is adopted as the thing Validate will submit next (see the new item below).
- [x] 12. Cancel during validation → progress window closes, no error dialog. With Wi-Fi on
      but no real connectivity, cancel can feel near-instantaneous — this is expected: the
      cancellation lands while `HttpClient` is still in DNS/connect, which fails fast when
      unreachable-but-on, and every `CancellationToken` in the Validate path is confirmed to
      reach `HttpClient` correctly (checked during the 2026-07-26 fix wave). With Wi-Fi off,
      the OS takes a different, slower path before the cancellable call is even reached, which
      is why cancel reads as slower there. Not a swallowed-cancellation bug.
- [x] 13. `Open the PDF report after saving` on → the PDF opens in the default viewer; off → it does not.
- [x] 14. Deactivate: `Open MTP file`, `Validate` and `Settings` grey out; `About` stays
      enabled; any open onboarding/progress window closes.
- [x] 15. Switch the editor theme light↔dark with a plugin window open → the window follows.
- [ ] 16. Open a real `.aml` file directly in the editor (the editor's own File > Open, not
      this plugin's menu), then click `Validate` with no picker in between — expect no
      picker, progress window appears, and the submit succeeds against the live Semodia API.
      This is the one step that actually confirms the `application/xml` content-type used for
      bare `.aml` uploads is correct — watch specifically for a 400/402 here; if it fails on
      content-type, switch `SemodiaMtpClient.ValidateAsync` to
      `model/vnd.automationml.main+XML` instead. Also try picking a bare `.aml` directly
      through `Open MTP file`'s widened dialog filter.
