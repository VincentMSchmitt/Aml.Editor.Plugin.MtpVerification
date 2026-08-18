# MTP Verification — Manual Sandbox Test

There is no automated coverage for the WPF shell (menu commands, windows, theming, activation).
Run this checklist by hand on Windows after any change touching the shell, activation, auth, or
the open/validate flows.

## Setup

1. `dotnet pack src/Aml.Editor.Plugin.MtpVerification -c Debug`
2. Launch `../References/AML Foundation/Aml.Editor.Plugin.Sdk/PlugInDevelopment_V8/Aml.Editor.Plugin.Sandbox/build/Debug/net8.0-windows/Aml.Editor.Plugin.Sandbox.exe`
   (a prebuilt sandbox host; if it's missing or stale, rebuild with `dotnet build Aml.Editor.Plugin.Sandbox.csproj` from that project's folder — its `.sln` was removed as part of `References/` cleanup, but the `.csproj` builds fine standalone).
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
- [ ] 5. With valid credentials stored, activation logs in without any prompt, and opening
      Settings shows the current auth state immediately — green "Logged in." right away,
      updating in place to "Logged in — `<plan>` plan." once the plan name arrives. With no
      stored credentials, Settings shows "No account signed in." (neutral). With
      stored-but-wrong credentials, Settings shows the sign-in failure message in red. All
      three states also live-update while Settings is open (e.g. after using Sign in/Forget).
      `Validate` itself stays disabled after activation even with valid credentials — it also
      needs a container open (see #7).
- [x] 6. With wrong credentials stored, activation shows the sign-in failure prompt; answering Yes opens Settings.
- [ ] 7. `Validate` requires both signed-in *and* a container open — order doesn't matter. Try
      both: open a container first (still logged out) → `Validate` stays disabled → sign in
      through Settings → `Validate` becomes enabled. Then the other order: sign in first with
      nothing open → `Validate` stays disabled → `Open MTP file` → `Validate` becomes enabled.
- [ ] 8. The one remaining Behaviour checkbox (`Open the PDF report after saving`) persists
      across an editor restart.
- [ ] 9. `Open MTP file` always opens the container's AML in the editor's document view and
      loads the container into memory — there is no setting that gates this anymore. Opening a
      structurally valid container whose embedded `.aml` does not actually parse shows an
      error box (mirroring the existing "not a real MTP file" and "no AML file present" error
      messages) instead of failing silently; any other exception shows a formatted
      `{ExceptionType}: {message}` error. None of these three error cases (or any other
      exception) load anything into memory, and `Validate` stays disabled throughout.
- [ ] 10. `Validate` with a container already open → progress window appears, save dialog
      follows, report is written. `Validate` no longer has (or ever shows) a file picker of
      its own — it only acts on whatever `Open MTP file` last loaded.
- [ ] 11. With nothing open, `Validate` is disabled and cannot be clicked at all (no picker, no
      prompt). Opening a container, then closing it via the editor's own close (not this
      plugin), clears the remembered container and greys `Validate` back out. Opening an
      unrelated document directly in the editor while a container is remembered also clears it
      and greys `Validate` out, *unless* that document is a real, parseable `.aml` file — in
      that case it is adopted as the thing Validate will submit next and `Validate` stays/becomes
      enabled (see the new item below).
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
      this plugin's menu) — `Validate` should flip from disabled to enabled the moment the
      file is adopted, with no action from this plugin's own menu. Click it and confirm the
      submit succeeds against the live Semodia API.
      This is the one step that actually confirms the `application/xml` content-type used for
      bare `.aml` uploads is correct — watch specifically for a 400/402 here; if it fails on
      content-type, switch `SemodiaMtpClient.ValidateAsync` to
      `model/vnd.automationml.main+XML` instead. Also try picking a bare `.aml` directly
      through `Open MTP file`'s widened dialog filter.
- [ ] 17. On plugin Activate, a toolbar appears in the editor's main toolbar with two icon
      buttons — Open MTP file and Validate — in addition to the existing `PlugIns` menu
      entries. Both icons render as actual glyphs (not blank squares or missing-resource
      boxes). They are static bundled bitmaps, not theme-reactive — confirm they still read
      clearly against both a light and a dark editor theme. Also confirm the two icons are
      roughly the same size as the AML Editor's own existing toolbar icons — they're 32x32
      PNGs with no explicit Width/Height set on the host's `Image` control, so they render at
      natural size and could look oversized next to the host's own icons.
- [ ] 18. Toolbar button enabled/disabled state always matches the corresponding `PlugIns`
      menu item's state, at every stage: before login, after login with no container open,
      after a container is opened, and while Validate is running.
- [ ] 19. Clicking the Open toolbar icon behaves identically to `PlugIns > Open MTP file`
      (picker, host save-prompt handling, editor document load), and clicking the Validate
      toolbar icon behaves identically to `PlugIns > Validate`.
- [ ] 20. Deactivate the plugin while its toolbar is showing → the toolbar is removed from the
      editor's main toolbar. Reactivate → exactly one toolbar reappears (no duplicate or
      orphaned toolbar left over from the previous activation), with both icon buttons
      enabled/disabled correctly for the plugin's current state (login/container status).
