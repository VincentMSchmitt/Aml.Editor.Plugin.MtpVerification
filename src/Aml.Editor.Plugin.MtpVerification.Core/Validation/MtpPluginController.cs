using Aml.Editor.Plugin.MtpVerification.Core.Auth;
using Aml.Editor.Plugin.MtpVerification.Core.Containers;
using Aml.Editor.Plugin.MtpVerification.Core.Credentials;
using Aml.Editor.Plugin.MtpVerification.Core.Editor;
using Aml.Editor.Plugin.MtpVerification.Core.Settings;

namespace Aml.Editor.Plugin.MtpVerification.Core.Validation;

/// <summary>
/// Owns the plugin's whole flow: activation, auto-login, the remembered container, and the
/// validation run. Deliberately free of WPF — every user interaction goes through
/// <see cref="IPluginUi"/> — so the flow can be tested without a window.
/// </summary>
public sealed class MtpPluginController
{
    private readonly ILocalPreflightValidator _preflight;
    private readonly IMtpContainerReader _reader;
    private readonly IValidationOrchestrator _orchestrator;
    private readonly ICredentialStore _credentials;
    private readonly ISemodiaAuthClient _authClient;
    private readonly IPluginSettingsStore _settingsStore;
    private readonly IPluginUi _ui;

    private PluginSettings _settings;
    private string? _containerPath;

    /// <summary>The temp copy of the embedded AML currently handed to the editor, if any (a bare
    /// .aml is opened in place and never recorded here). Deleted as soon as the editor stops
    /// showing it — see <see cref="TempAmlWorkspace"/>.</summary>
    private string? _extractedAmlPath;

    /// <summary>
    /// Set right before calling <see cref="IPluginUi.OpenInEditor"/> and consumed by whichever
    /// of <see cref="OnEditorDocumentChanged"/> / <see cref="OnEditorDocumentClosed"/> the host
    /// calls first afterward, regardless of what (if anything) it reports. Deliberately not
    /// path-based, and deliberately not scoped to just the "changed" callback: confirmed against
    /// the real AML Editor (not just the open-source sandbox) that ChangeAMLFilePath never fires
    /// for a plugin-triggered OpenCAEXFile call — instead the host fires DocumentUnLoaded as a
    /// side effect of its own document-swap machinery immediately after OpenInEditor returns,
    /// which OnEditorDocumentClosed used to treat as a genuine close and wipe the just-opened
    /// container, leaving Validate stuck disabled.
    /// </summary>
    private bool _awaitingOwnEditorEcho;

    /// <summary>Raised whenever menu-command enablement or the auth state may have changed.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Whether the plugin is activated, and so whether its commands do anything.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Whether a sign-in has succeeded in this session.</summary>
    public bool IsLoggedIn { get; private set; }

    /// <summary>Drives the Settings window's status text; see <see cref="SetAuthState"/>.</summary>
    public AuthState AuthState { get; private set; } = AuthState.NoAccount;

    /// <summary>The signed-in account's plan, or null when signed out or unknown.</summary>
    public string? PlanName { get; private set; }

    /// <summary>The exact wording to show for the current <see cref="AuthState"/>.</summary>
    public string? AuthMessage { get; private set; }

    /// <summary>Whether the Open command should be enabled.</summary>
    public bool CanOpen => IsActive;

    /// <summary>
    /// Whether the Validate command should be enabled: active, signed in, and holding a container
    /// that <see cref="OpenContainer"/> has already loaded.
    /// </summary>
    public bool CanValidate => IsActive && IsLoggedIn && _containerPath is not null;

    /// <summary>Whether a saved report is launched in the default viewer. Persisted on set.</summary>
    public bool OpenPdfAfterSave
    {
        get => _settings.OpenPdfAfterSave;
        set { _settings.OpenPdfAfterSave = value; SaveSettings(); }
    }

    /// <summary>Whether onboarding is suppressed on activation. Persisted on set.</summary>
    public bool DontShowOnboardingAgain
    {
        get => _settings.DontShowOnboardingAgain;
        set { _settings.DontShowOnboardingAgain = value; SaveSettings(); }
    }

    /// <summary>Creates the controller over everything it drives.</summary>
    /// <param name="preflight">Runs the local checks before a container is submitted.</param>
    /// <param name="reader">Reads container metadata and extracts the embedded AML.</param>
    /// <param name="orchestrator">Runs the validation pipeline.</param>
    /// <param name="credentials">Stores the sign-in the plugin re-uses across sessions.</param>
    /// <param name="authClient">Verifies credentials when they are saved.</param>
    /// <param name="settingsStore">Loads and persists the plugin's settings.</param>
    /// <param name="ui">Every user-facing interaction, so this class stays testable without a Window.</param>
    public MtpPluginController(
        ILocalPreflightValidator preflight,
        IMtpContainerReader reader,
        IValidationOrchestrator orchestrator,
        ICredentialStore credentials,
        ISemodiaAuthClient authClient,
        IPluginSettingsStore settingsStore,
        IPluginUi ui)
    {
        _preflight = preflight;
        _reader = reader;
        _orchestrator = orchestrator;
        _credentials = credentials;
        _authClient = authClient;
        _settingsStore = settingsStore;
        _ui = ui;

        _settings = settingsStore.Load();
    }

    /// <summary>
    /// Activates the plugin: sweeps orphaned temp workspaces, reloads settings, restores the
    /// stored sign-in, and shows onboarding unless the user has turned it off.
    /// </summary>
    /// <returns>A task that completes once the stored credentials have been checked.</returns>
    public async Task ActivateAsync()
    {
        IsActive = true;
        TempAmlWorkspace.SweepOrphanedSessions();
        _settings = _settingsStore.Load();
        RaiseStateChanged();

        if (!_settings.DontShowOnboardingAgain)
            _ui.OpenOnboarding();

        await TryAutoLoginAsync();
    }

    /// <summary>
    /// Deactivates the plugin, closing transient windows and dropping the remembered container so
    /// a later activation does not act on stale state.
    /// </summary>
    public void Deactivate()
    {
        IsActive = false;
        IsLoggedIn = false;
        _containerPath = null;
        _awaitingOwnEditorEcho = false;
        DiscardExtractedAml();
        TempAmlWorkspace.CleanupSession();
        // CloseTransientWindows first: that's what actually requests cancellation of an
        // in-flight ValidateAsync. Resetting the orchestrator's cached JWT before that run has
        // unwound would be an unsynchronised write racing its own read.
        _ui.CloseTransientWindows();
        _orchestrator.ResetSession();
        RaiseStateChanged();
    }

    /// <summary>
    /// Picks a container, remembers it, and always hands its embedded AML to the editor.
    /// Returns true when a container is remembered afterwards. This is the only way a
    /// container gets loaded — <see cref="ValidateAsync"/> never picks one itself, it only
    /// acts on whatever is already remembered, and stays disabled (<see cref="CanValidate"/>)
    /// until this has succeeded at least once.
    /// </summary>
    /// <returns>True when a container is remembered afterwards.</returns>
    public bool OpenContainer()
    {
        if (!PickAndRememberContainer()) return false;
        OpenEmbeddedAmlInEditor(_containerPath!);
        return true;
    }

    /// <summary>
    /// Validates the remembered container, showing progress throughout, then offers to save the
    /// report. Never picks a container itself — <see cref="OpenContainer"/> is the only way one
    /// is loaded.
    /// </summary>
    /// <returns>A task that completes when the run has finished and its result been reported.</returns>
    public async Task ValidateAsync()
    {
        if (_containerPath is null) return;

        var containerPath = _containerPath;
        ValidationOutcome outcome;
        try
        {
            outcome = await _ui.RunWithProgress(
                $"Validating {Path.GetFileName(containerPath)}…",
                async (progress, ct) =>
                {
                    // One static line: the orchestrator has no progress parameter to report
                    // finer-grained stages through, so anything more specific here would be a
                    // lie the moment the submit-then-poll run moves past its first step.
                    progress.Report("Uploading and validating — this can take up to a minute…");
                    return await _orchestrator.ValidateAsync(containerPath, ct);
                });
        }
        catch (OperationCanceledException) { return; }
        catch (AuthenticationException ex) { _ui.ShowError(ex.Message); return; }
        catch (ValidationTokenException ex) { _ui.ShowError(ex.Message); return; }
        catch (RemoteValidationException ex) { _ui.ShowError($"Server error: {ex.Message}"); return; }
        catch (Exception ex) { _ui.ShowError($"Unexpected error: {ex.Message}"); return; }

        // A deactivation mid-run may have landed without the orchestrator observing the
        // cancellation token, so re-check before acting on a result for a plugin that is no
        // longer active.
        if (!IsActive) return;

        if (outcome.PreflightBlocked)
        {
            _ui.ShowError("Preflight failed: " + string.Join("; ",
                outcome.Diagnostics.Where(d => d.Blocking).Select(d => d.Message)));
            return;
        }

        if (outcome.PdfBytes is null)
        {
            _ui.ShowInfo($"Report {outcome.ReportId} was submitted but is not ready yet — run Validate again shortly.");
            return;
        }

        var target = _ui.PickSaveTarget($"mtp-report-{outcome.ReportId}.pdf");
        if (string.IsNullOrEmpty(target)) return;

        try
        {
            await File.WriteAllBytesAsync(target, outcome.PdfBytes);
        }
        catch (Exception ex)
        {
            _ui.ShowError($"Could not save the report: {ex.Message}");
            return;
        }

        _ui.ShowInfo(outcome.IsRedacted
            ? $"Report saved to:\n{target}\n\nThe report is redacted — your account is on a free plan."
            : $"Report saved to:\n{target}");

        if (_settings.OpenPdfAfterSave) _ui.LaunchFile(target);
    }

    /// <summary>Called when the editor's active document closes (host's INotifyAMLDocumentLoad.DocumentUnLoaded).</summary>
    public void OnEditorDocumentClosed()
    {
        // The real AML Editor fires this as a side effect of its own document-swap machinery
        // immediately after our own OpenInEditor call returns — not only on a genuine
        // user-driven close, and ChangeAMLFilePath does not reliably fire for that flow at all.
        // The first close right after our own open is that noise, not "the user closed
        // everything" — swallow it the same way OnEditorDocumentChanged swallows its echo.
        if (_awaitingOwnEditorEcho)
        {
            _awaitingOwnEditorEcho = false;
            return;
        }

        _containerPath = null;
        DiscardExtractedAml();
        RaiseStateChanged();
    }

    /// <summary>
    /// Called on every editor open/switch (host's ChangeAMLFilePath), including the echo of
    /// our own OpenInEditor calls. <paramref name="amlFilePath"/> is null on close, which
    /// <see cref="OnEditorDocumentClosed"/> already handles, so this ignores that case.
    /// </summary>
    public void OnEditorDocumentChanged(string? amlFilePath)
    {
        if (amlFilePath is null) return;
        if (_awaitingOwnEditorEcho)
        {
            _awaitingOwnEditorEcho = false;
            return; // this is our own open confirming itself
        }

        // The editor now shows something we did not open ourselves. A bare .aml file that
        // actually parses becomes the thing Validate will submit next, exactly as if the user
        // had picked it through our own dialog; anything else invalidates the remembered
        // container so Validate falls back to its picker rather than resubmitting stale state.
        // Whatever the editor moved to, it is no longer our extracted copy — the copy can go
        // even when the new document is adopted below.
        if (!string.Equals(amlFilePath, _extractedAmlPath, StringComparison.OrdinalIgnoreCase))
            DiscardExtractedAml();

        if (_reader.IsBareAmlFile(amlFilePath) && TryAdoptDirectAmlFile(amlFilePath))
            return;

        _containerPath = null;
        RaiseStateChanged();
    }

    /// <summary>Deletes the temp copy currently handed to the editor, if there is one. Safe to
    /// call repeatedly and safe when the host still holds the file — see
    /// <see cref="TempAmlWorkspace.TryDelete"/>.</summary>
    private void DiscardExtractedAml()
    {
        TempAmlWorkspace.TryDelete(_extractedAmlPath);
        _extractedAmlPath = null;
    }

    /// <summary>Called when the editor itself is closing (host's INotifyAMLDocumentLoad.ApplicationClose).</summary>
    /// <returns>Nothing; the call is a cleanup notification.</returns>
    public void OnApplicationClose()
    {
        DiscardExtractedAml();
        TempAmlWorkspace.CleanupSession();
    }

    /// <summary>Reads the stored sign-in, so the settings window can prefill its fields.</summary>
    /// <returns>The stored credential, or null when nothing is stored.</returns>
    public StoredCredential? GetSavedCredentials() => _credentials.Get();

    /// <summary>
    /// Verifies an email and password against the service and stores them only if they work, so a
    /// credential that cannot sign in is never persisted.
    /// </summary>
    /// <param name="email">The address to verify.</param>
    /// <param name="password">The password to verify.</param>
    /// <returns>Whether the pair was accepted, and the wording to show for that result.</returns>
    public async Task<CredentialOutcome> SaveAndVerifyAsync(string email, string password)
    {
        try
        {
            _credentials.Set(new StoredCredential(email, password));
        }
        catch (Exception ex)
        {
            // Nothing was stored, so there is nothing to verify.
            return new CredentialOutcome(false, $"Could not save credentials: {ex.Message}");
        }

        _orchestrator.ResetSession();
        return await VerifyLoginAsync(email, password);
    }

    /// <summary>Removes the stored sign-in and resets the session so no cached token survives it.</summary>
    /// <returns>The outcome, worded for display.</returns>
    public CredentialOutcome ClearCredentials()
    {
        try
        {
            _credentials.Clear();
        }
        catch (Exception ex)
        {
            return new CredentialOutcome(false, $"Could not clear credentials: {ex.Message}");
        }

        _orchestrator.ResetSession();
        SetAuthState(AuthState.NoAccount);
        return new CredentialOutcome(true, "Signed out.");
    }

    /// <summary>
    /// Picks a container via the UI and, on success, remembers it. Backs the explicit Open MTP
    /// file command — the only way a container gets loaded from a file dialog.
    /// </summary>
    private bool PickAndRememberContainer()
    {
        var path = _ui.PickContainer();
        if (string.IsNullOrEmpty(path)) return false;
        return LoadAndRememberContainer(path);
    }

    /// <summary>
    /// Runs local preflight plus a real parse of the embedded/bare AML, and only remembers
    /// <paramref name="path"/> once both succeed — nothing that fails this is ever loaded into
    /// memory, and every failure surfaces as an error box rather than silently doing nothing.
    /// </summary>
    private bool LoadAndRememberContainer(string path)
    {
        var result = _preflight.Validate(path);
        if (result.HasBlockingErrors)
        {
            var joined = string.Join("; ", result.Diagnostics.Where(d => d.Blocking).Select(d => d.Message));
            _ui.ShowError($"Could not open container: {joined}");
            return false;
        }

        // Not blocking at the preflight level — the orchestrator deliberately lets the server
        // rule on this — but there is nothing to open or hand to the editor without it, so
        // this refuses it explicitly rather than remembering an unusable path.
        if (result.Diagnostics.Any(d => d.Code == LocalPreflightValidator.NoAmlEntryCode))
        {
            _ui.ShowError("Could not open container: no .aml entry found inside the container.");
            return false;
        }

        try
        {
            _reader.Read(path);
        }
        catch (ContainerFormatException ex)
        {
            _ui.ShowError($"Could not open container: {ex.Message}");
            return false;
        }
        catch (Exception ex)
        {
            _ui.ShowError($"{ex.GetType().Name}: {ex.Message}");
            return false;
        }

        _containerPath = path;
        RaiseStateChanged();
        return true;
    }

    /// <summary>
    /// Hands the embedded (or, for a bare .aml file, the file itself) AML to the editor.
    /// </summary>
    private void OpenEmbeddedAmlInEditor(string containerPath)
    {
        string amlPath;
        if (_reader.IsBareAmlFile(containerPath))
        {
            amlPath = containerPath;
        }
        else
        {
            // The previous copy is about to stop being the editor's document either way.
            DiscardExtractedAml();
            try
            {
                amlPath = _reader.ExtractEmbeddedAml(containerPath);
            }
            catch (Exception ex)
            {
                _ui.ShowError($"The container was loaded, but the embedded AML could not be extracted: {ex.Message}");
                return;
            }

            _extractedAmlPath = amlPath;
        }

        // Set before calling OpenInEditor: the editor's own ChangeAMLFilePath callback for
        // this exact open can land synchronously/re-entrantly inside that call, and
        // OnEditorDocumentChanged needs to already recognise it as our own open.
        _awaitingOwnEditorEcho = true;

        EditorOpenResult editor;
        try
        {
            editor = _ui.OpenInEditor(amlPath);
        }
        catch (Exception ex)
        {
            editor = EditorOpenResult.Failed(ex.Message);
        }

        switch (editor.Status)
        {
            case EditorOpenStatus.Failed:
                _awaitingOwnEditorEcho = false;
                DiscardExtractedAml(); // never reached the editor, so nothing can be holding it
                _ui.ShowError($"The container was loaded, but the editor did not open it: {editor.Reason}");
                break;
            case EditorOpenStatus.Cancelled:
                // The user declined the host's own save prompt — the editor never actually
                // switched to our file, so there is no echo coming for a later
                // ChangeAMLFilePath to be mistaken for.
                _awaitingOwnEditorEcho = false;
                DiscardExtractedAml();
                break;
        }
    }

    /// <summary>
    /// Tries to adopt a bare .aml file the editor is now showing (opened directly by the
    /// user, not through our own picker) as the thing Validate will submit next. Declines
    /// silently on anything unparseable — the user never asked us to open it, so falling back
    /// to our own picker on the next Validate is the right outcome, not an error dialog.
    /// </summary>
    private bool TryAdoptDirectAmlFile(string amlPath)
    {
        try
        {
            _reader.Read(amlPath);
        }
        catch (Exception)
        {
            return false;
        }

        _containerPath = amlPath;
        RaiseStateChanged();
        return true;
    }

    /// <summary>
    /// The activation-time login. A failure is not fatal — the user can still open
    /// containers — so it only offers a route to the settings dialog.
    /// </summary>
    private async Task TryAutoLoginAsync()
    {
        var stored = _credentials.Get();
        if (stored is null) return;

        string jwt;
        try
        {
            jwt = await _authClient.LoginAsync(stored.Email, stored.Password, CancellationToken.None);
        }
        catch (Exception ex)
        {
            var reason = ex is AuthenticationException
                ? "invalid email or password"
                : "the Semodia service could not be reached";
            SetAuthState(AuthState.Error, $"Sign-in failed: {reason}.");

            if (_ui.AskOpenSettings($"Automatic sign-in failed: {reason}.\n\nOpen Settings now?"))
                _ui.OpenSettings();
            return;
        }

        // Shown immediately without the plan name — see FetchPlanNameAsync — so activation
        // never blocks on an extra round trip just to paint the Settings status line.
        SetAuthState(AuthState.LoggedIn, "Logged in.");
        _ = FetchPlanNameAsync(jwt);
    }

    /// <summary>
    /// Best-effort: fills in the plan name once it arrives and live-updates any open Settings
    /// window via <see cref="StateChanged"/>. A failure here must not change the login state —
    /// it only means the status text stays at the plain "Logged in." wording.
    /// </summary>
    private async Task FetchPlanNameAsync(string jwt)
    {
        try
        {
            var plan = await _authClient.GetPlanNameAsync(jwt, CancellationToken.None);
            // Guard against a sign-out (or a fresh failed sign-in) racing this fetch.
            if (AuthState == AuthState.LoggedIn)
                SetAuthState(AuthState.LoggedIn, $"Logged in — {plan} plan.", plan);
        }
        catch
        {
            // best-effort — see summary above.
        }
    }

    private async Task<CredentialOutcome> VerifyLoginAsync(string email, string password)
    {
        try
        {
            var jwt = await _authClient.LoginAsync(email, password, CancellationToken.None);
            var plan = await _authClient.GetPlanNameAsync(jwt, CancellationToken.None);
            var message = $"Signed in — {plan} plan.";
            SetAuthState(AuthState.LoggedIn, message, plan);
            return new CredentialOutcome(true, message);
        }
        catch (AuthenticationException)
        {
            const string message = "Sign-in failed: invalid email or password.";
            SetAuthState(AuthState.Error, message);
            return new CredentialOutcome(false, message);
        }
        catch (RemoteValidationException)
        {
            const string message = "Sign-in failed: could not reach the Semodia service. Please try again later.";
            SetAuthState(AuthState.Error, message);
            return new CredentialOutcome(false, message);
        }
        catch (Exception)
        {
            const string message = "Sign-in failed: unexpected error.";
            SetAuthState(AuthState.Error, message);
            return new CredentialOutcome(false, message);
        }
    }

    private void SetAuthState(AuthState state, string? message = null, string? planName = null)
    {
        AuthState = state;
        AuthMessage = message;
        PlanName = planName;
        IsLoggedIn = state == AuthState.LoggedIn;
        RaiseStateChanged();
    }

    private void SaveSettings()
    {
        try
        {
            _settingsStore.Save(_settings);
        }
        catch (Exception ex)
        {
            _ui.ShowError($"Could not save settings: {ex.Message}");
        }
    }

    /// <summary>
    /// Can fire from an `await` continuation and reaches WPF command state with no Dispatcher
    /// marshal. That is safe only because nothing on the activation path calls
    /// ConfigureAwait(false) — the Dispatcher's SynchronizationContext is preserved end to
    /// end, so every continuation, including this one, still runs on the UI thread. Don't add
    /// ConfigureAwait(false) upstream of this without revisiting that.
    /// </summary>
    private void RaiseStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);
}
