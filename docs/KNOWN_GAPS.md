# Known gaps

Findings from reviews that were deliberately deferred rather than fixed. Each is real;
none blocks the feature it was found in. Delete an entry when it is fixed.

## Minor findings from the plugin-menu review (2026-07-26)

- `WpfPluginUi.OpenInEditor` (`src/Aml.Editor.Plugin.MtpVerification/WpfPluginUi.cs:113`) discards
  `EditorCommandArguments.Error` and returns the fixed string "editor could not open the file".
  That reason is now the body of an error dialog, where a generic sentence gives the user nothing
  to act on.
- The failure message "The container was loaded, but the editor did not open it"
  (`src/Aml.Editor.Plugin.MtpVerification.Core/Services/MtpPluginController.cs:133`) also fires
  when `ExtractEmbeddedAml` throws — i.e. before the editor was ever called — so it can blame the
  editor for a temp-file failure. `OpenContainer`'s try/catch
  (`MtpPluginController.cs:122-129`) wraps both the extraction call and the editor call.

## Pre-existing, out of scope when found (2026-07-26)

- `OpenContainer()` blocks the UI thread on ZIP open and a temp-file extraction (the full
  `CAEXDocument` parse this used to also pay for was removed by the 2026-07-26 fix wave — see
  finding 1 of that review — but the ZIP read and extraction remain synchronous). A large MTP
  still freezes the editor's menu rather than just the plugin's own button.
- `ExtractEmbeddedAml` writes `mtp-aml-{guid}.aml` into `%TEMP%` and nothing ever deletes it.

## `IProgressSink` carries one static line (2026-07-26 fix wave)

`MtpPluginController.ValidateAsync` reports a single status line before handing off to
`IValidationOrchestrator.ValidateAsync`, which has no progress parameter — so the controller has
no way to observe or report the submit/poll steps the orchestrator actually runs through (a
`{0,2,3,5,8,13}`-second backoff schedule). The line was reworded to stay true for the whole run
("Uploading and validating — this can take up to a minute…") rather than claim a stage that
cannot be observed. Finer-grained progress needs a progress parameter threaded through
`IValidationOrchestrator.ValidateAsync` and `ValidationOrchestrator` itself — out of scope for
that fix wave.
