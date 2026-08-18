using Aml.Editor.Plugin.MtpVerification.Core.Auth;
using Aml.Editor.Plugin.MtpVerification.Core.Containers;
using Aml.Editor.Plugin.MtpVerification.Core.Credentials;
using Aml.Editor.Plugin.MtpVerification.Core.Editor;
using Aml.Editor.Plugin.MtpVerification.Core.Settings;
using Aml.Editor.Plugin.MtpVerification.Core.Tests.Fakes;
using Aml.Editor.Plugin.MtpVerification.Core.Validation;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class MtpPluginControllerFlowTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mtp-flow-" + Guid.NewGuid());

    public MtpPluginControllerFlowTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private string Path_(string name) => Path.Combine(_dir, name);

    private sealed class StubReader : IMtpContainerReader
    {
        public List<string> ExtractCalls { get; } = new();
        public Exception? ReadThrows { get; set; }

        public MtpContext Read(string p)
        {
            if (ReadThrows is not null) throw ReadThrows;
            return new(p, "Module", "1.0", "3.0", 2);
        }

        public string ExtractEmbeddedAml(string p)
        {
            ExtractCalls.Add(p);
            return p + ".aml";
        }

        public bool IsBareAmlFile(string p) => p.EndsWith(".aml", StringComparison.OrdinalIgnoreCase);
    }

    private sealed class StubPreflight(bool blocking = false, IReadOnlyList<Diagnostic>? diagnostics = null)
        : ILocalPreflightValidator
    {
        public PreflightResult Validate(string containerPath) => new(
            diagnostics ?? (blocking
                ? new[] { new Diagnostic("BAD", "not a zip", true) }
                : Array.Empty<Diagnostic>()));
    }

    private sealed class StubOrchestrator(ValidationOutcome? outcome = null, Exception? throws = null)
        : IValidationOrchestrator
    {
        public int ValidateCount { get; private set; }
        public string? LastPath { get; private set; }

        public Task<ValidationOutcome> ValidateAsync(string containerPath, CancellationToken ct)
        {
            ValidateCount++;
            LastPath = containerPath;
            ct.ThrowIfCancellationRequested();
            if (throws is not null) throw throws;
            return Task.FromResult(outcome
                ?? new ValidationOutcome(false, Array.Empty<Diagnostic>(), "r1", new byte[] { 1, 2, 3 }, false));
        }

        public void ResetSession() { }
    }

    private sealed class OkAuth : ISemodiaAuthClient
    {
        public Task<string> LoginAsync(string e, string p, CancellationToken ct) => Task.FromResult("jwt");
        public Task<string> GetPlanNameAsync(string jwt, CancellationToken ct) => Task.FromResult("Personal Pro");
    }

    private static MtpPluginController Build(
        FakePluginUi ui,
        IMtpContainerReader reader,
        IValidationOrchestrator orchestrator,
        PluginSettings? settings = null,
        ILocalPreflightValidator? preflight = null)
    {
        var credentials = new InMemoryCredentialStore();
        credentials.Set(new StoredCredential("a@b.c", "pw"));
        var store = new InMemorySettingsStore
        {
            Current = settings ?? new PluginSettings { DontShowOnboardingAgain = true }
        };
        return new MtpPluginController(
            preflight ?? new StubPreflight(), reader, orchestrator, credentials, new OkAuth(), store, ui);
    }

    [Fact]
    public void Open_remembers_the_container_and_opens_it_in_the_editor()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var reader = new StubReader();
        var controller = Build(ui, reader, new StubOrchestrator());

        var opened = controller.OpenContainer();

        Assert.True(opened);
        Assert.Equal(new[] { Path_("a.mtp") }, reader.ExtractCalls);
        Assert.Single(ui.EditorOpens);
        Assert.Empty(ui.Errors);
    }

    [Fact]
    public void Open_does_nothing_when_the_picker_is_cancelled()
    {
        var ui = new FakePluginUi();
        var reader = new StubReader();
        var controller = Build(ui, reader, new StubOrchestrator());

        var opened = controller.OpenContainer();

        Assert.False(opened);
        Assert.Empty(reader.ExtractCalls);
        Assert.Empty(ui.Errors);
    }

    [Fact]
    public void Open_reports_an_unreadable_container_and_remembers_nothing()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("bad.mtp"));
        var controller = Build(ui, new StubReader(), new StubOrchestrator(), preflight: new StubPreflight(blocking: true));

        var opened = controller.OpenContainer();

        Assert.False(opened);
        Assert.Contains(ui.Errors, e => e.Contains("Could not open container"));
        Assert.Empty(ui.EditorOpens);
    }

    [Fact]
    public void Open_refuses_a_container_with_no_aml_entry_even_though_preflight_does_not_block_it()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("no-aml.mtp"));
        var reader = new StubReader();
        var noAmlDiagnostics = new[] { new Diagnostic("LOCAL_NO_AML_ENTRY", "No .aml entry found inside the container.", false) };
        var controller = Build(ui, reader, new StubOrchestrator(),
            preflight: new StubPreflight(diagnostics: noAmlDiagnostics));

        var opened = controller.OpenContainer();

        Assert.False(opened);
        Assert.Contains(ui.Errors, e => e.Contains("no .aml entry"));
        Assert.Empty(reader.ExtractCalls);
        Assert.Empty(ui.EditorOpens);
    }

    [Fact]
    public async Task Open_rejects_a_container_whose_embedded_aml_does_not_parse_and_remembers_nothing()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("bad-content.mtp"));
        var reader = new StubReader { ReadThrows = new ContainerFormatException("Failed to parse embedded AML: bad XML") };
        var orchestrator = new StubOrchestrator();
        var controller = Build(ui, reader, orchestrator);

        var opened = controller.OpenContainer();

        Assert.False(opened);
        Assert.Contains(ui.Errors, e => e.Contains("Failed to parse embedded AML"));
        Assert.Empty(reader.ExtractCalls);
        Assert.Empty(ui.EditorOpens);

        // Nothing was remembered, so Validate stays disabled and does nothing if called anyway.
        Assert.False(controller.CanValidate);
        await controller.ValidateAsync();

        Assert.Equal(0, orchestrator.ValidateCount);
    }

    [Fact]
    public void Open_reports_a_generic_exception_in_a_formatted_shortened_form()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("locked.mtp"));
        var reader = new StubReader { ReadThrows = new IOException("The process cannot access the file") };
        var controller = Build(ui, reader, new StubOrchestrator());

        var opened = controller.OpenContainer();

        Assert.False(opened);
        Assert.Contains(ui.Errors, e => e.StartsWith("IOException: "));
    }

    [Fact]
    public async Task A_spurious_document_unloaded_right_after_open_does_not_invalidate_the_container()
    {
        // Regression test (real-host evidence, not speculation): the real AML Editor fires
        // DocumentUnLoaded as a side effect of its own document-swap machinery immediately
        // after our own OpenInEditor call returns — not only on a genuine user-driven close.
        // ChangeAMLFilePath never fires at all for this flow in the real host. The first
        // DocumentUnLoaded right after our own open must be treated as noise from that open,
        // not as "the user closed everything."
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var orchestrator = new StubOrchestrator();
        var controller = Build(ui, new StubReader(), orchestrator);
        await controller.ActivateAsync();

        controller.OpenContainer();
        controller.OnEditorDocumentClosed();

        Assert.True(controller.CanValidate);
        await controller.ValidateAsync();
        Assert.Equal(1, orchestrator.ValidateCount);
    }

    [Fact]
    public async Task Editor_document_closed_forgets_the_remembered_container()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var orchestrator = new StubOrchestrator();
        var controller = Build(ui, new StubReader(), orchestrator);
        controller.OpenContainer();
        // The first DocumentUnLoaded right after our own open is noise from that open (see
        // A_spurious_document_unloaded_right_after_open_does_not_invalidate_the_container) —
        // consume it here so the *next* close genuinely represents the user closing the
        // document afterwards.
        controller.OnEditorDocumentClosed();

        controller.OnEditorDocumentClosed();

        Assert.False(controller.CanValidate);
        await controller.ValidateAsync();

        Assert.Equal(0, orchestrator.ValidateCount);
    }

    [Fact]
    public async Task Our_own_editor_open_does_not_self_invalidate_via_ChangeAMLFilePath()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var reader = new StubReader();
        var orchestrator = new StubOrchestrator();
        var controller = Build(ui, reader, orchestrator);

        controller.OpenContainer();
        // Regression check for the real-world bug: the host's echoed path (sourced from
        // Aml.Engine's own CAEXDocument.FilePath) is not guaranteed to match the temp path we
        // handed to OpenInEditor byte-for-byte. The very first ChangeAMLFilePath call after our
        // own open must be swallowed as "our own echo" regardless of what path it carries — not
        // just when it happens to match exactly.
        controller.OnEditorDocumentChanged(Path_("totally-different-path-from-aml-engine.aml"));

        Assert.Empty(ui.Errors);
        // The remembered container must still be usable — Validate should not re-prompt.
        await controller.ValidateAsync();
        Assert.Empty(ui.ContainerPicks);
        Assert.Equal(1, orchestrator.ValidateCount);
    }

    [Fact]
    public async Task Switching_to_an_unrelated_document_forgets_the_remembered_container()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var reader = new StubReader();
        var orchestrator = new StubOrchestrator();
        var controller = Build(ui, reader, orchestrator);
        controller.OpenContainer();
        // The first ChangeAMLFilePath after our own open is always the echo of that open (see
        // Our_own_editor_open_does_not_self_invalidate_via_ChangeAMLFilePath) — consume it here
        // so the *next* call genuinely represents the user switching documents afterwards.
        controller.OnEditorDocumentChanged(Path_("a.mtp") + ".aml");

        controller.OnEditorDocumentChanged(Path_("completely-unrelated.txt"));

        Assert.False(controller.CanValidate);
        await controller.ValidateAsync();

        Assert.Equal(0, orchestrator.ValidateCount);
    }

    [Fact]
    public async Task An_empty_echoed_path_right_after_open_does_not_invalidate_the_container()
    {
        // Regression test: if Aml.Engine ever echoes back an empty/unset FilePath for the
        // just-loaded document (rather than the path we extracted to), the old exact-path-match
        // guard would treat it as "not our echo", IsBareAmlFile("") would reject the adoption
        // fallback too, and the container would be wiped right after a successful Open MTP file.
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var reader = new StubReader();
        var orchestrator = new StubOrchestrator();
        var controller = Build(ui, reader, orchestrator);
        await controller.ActivateAsync();

        controller.OpenContainer();
        controller.OnEditorDocumentChanged(string.Empty);

        Assert.True(controller.CanValidate);
        await controller.ValidateAsync();
        Assert.Equal(1, orchestrator.ValidateCount);
    }

    [Fact]
    public async Task A_directly_opened_bare_aml_file_is_adopted_and_validate_skips_the_picker()
    {
        var ui = new FakePluginUi();
        var reader = new StubReader();
        var orchestrator = new StubOrchestrator();
        var controller = Build(ui, reader, orchestrator);

        controller.OnEditorDocumentChanged(Path_("direct.aml"));
        await controller.ValidateAsync();

        Assert.Empty(ui.ContainerPicks);
        Assert.Equal(Path_("direct.aml"), orchestrator.LastPath);
        Assert.Equal(1, orchestrator.ValidateCount);
    }

    [Fact]
    public async Task An_unparseable_directly_opened_aml_file_is_not_adopted()
    {
        var ui = new FakePluginUi();
        var reader = new StubReader { ReadThrows = new ContainerFormatException("bad AML") };
        var orchestrator = new StubOrchestrator();
        var controller = Build(ui, reader, orchestrator);

        controller.OnEditorDocumentChanged(Path_("direct.aml"));

        Assert.False(controller.CanValidate);
        await controller.ValidateAsync();

        Assert.Equal(0, orchestrator.ValidateCount);
    }

    [Fact]
    public void Open_reports_an_editor_failure_but_still_remembers_the_container()
    {
        var ui = new FakePluginUi { EditorResult = EditorOpenResult.Failed("editor unavailable") };
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var controller = Build(ui, new StubReader(), new StubOrchestrator());

        var opened = controller.OpenContainer();

        Assert.True(opened);
        Assert.Contains(ui.Errors, e => e.Contains("editor unavailable"));
    }

    [Fact]
    public void Open_stays_silent_when_the_user_declines_the_hosts_prompt()
    {
        var ui = new FakePluginUi { EditorResult = EditorOpenResult.Cancelled };
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var controller = Build(ui, new StubReader(), new StubOrchestrator());

        controller.OpenContainer();

        Assert.Empty(ui.Errors);
    }

    [Fact]
    public async Task Validate_uses_the_remembered_container_without_asking_again()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        ui.SaveTargetPicks.Enqueue(Path_("report.pdf"));
        var orchestrator = new StubOrchestrator();
        var controller = Build(ui, new StubReader(), orchestrator);
        controller.OpenContainer();

        await controller.ValidateAsync();

        Assert.Equal(Path_("a.mtp"), orchestrator.LastPath);
        Assert.Empty(ui.ContainerPicks);
        Assert.Equal(1, orchestrator.ValidateCount);
    }

    [Fact]
    public async Task Validate_does_nothing_when_no_container_is_open()
    {
        var ui = new FakePluginUi();
        var orchestrator = new StubOrchestrator();
        var controller = Build(ui, new StubReader(), orchestrator);

        Assert.False(controller.CanValidate);
        await controller.ValidateAsync();

        Assert.Equal(0, orchestrator.ValidateCount);
        Assert.Empty(ui.Errors);
        Assert.Empty(ui.EditorOpens);
    }

    [Fact]
    public async Task Validate_saves_the_report_and_launches_it()
    {
        var target = Path_("report.pdf");
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        ui.SaveTargetPicks.Enqueue(target);
        var controller = Build(ui, new StubReader(), new StubOrchestrator());
        await controller.ActivateAsync();
        controller.OpenContainer();

        await controller.ValidateAsync();

        Assert.True(File.Exists(target));
        Assert.Equal(new byte[] { 1, 2, 3 }, await File.ReadAllBytesAsync(target));
        Assert.Equal(new[] { target }, ui.LaunchedFiles);
        Assert.Contains(ui.Infos, i => i.Contains(target));
        Assert.Equal("mtp-report-r1.pdf", ui.LastSaveSuggestion);
    }

    [Fact]
    public async Task Validate_does_not_launch_the_report_when_the_toggle_is_off()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        ui.SaveTargetPicks.Enqueue(Path_("report.pdf"));
        var controller = Build(ui, new StubReader(), new StubOrchestrator(),
            new PluginSettings { DontShowOnboardingAgain = true, OpenPdfAfterSave = false });
        controller.OpenContainer();

        await controller.ValidateAsync();

        Assert.Empty(ui.LaunchedFiles);
    }

    [Fact]
    public async Task Validate_ends_silently_when_the_save_dialog_is_cancelled()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var controller = Build(ui, new StubReader(), new StubOrchestrator());
        controller.OpenContainer();

        await controller.ValidateAsync();

        Assert.Empty(ui.Errors);
        Assert.Empty(ui.LaunchedFiles);
    }

    [Fact]
    public async Task Validate_reports_a_redacted_report()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        ui.SaveTargetPicks.Enqueue(Path_("report.pdf"));
        var outcome = new ValidationOutcome(false, Array.Empty<Diagnostic>(), "r1", new byte[] { 9 }, true);
        var controller = Build(ui, new StubReader(), new StubOrchestrator(outcome));
        await controller.ActivateAsync();
        controller.OpenContainer();

        await controller.ValidateAsync();

        Assert.Contains(ui.Infos, i => i.Contains("redacted"));
    }

    [Fact]
    public async Task Validate_reports_blocking_preflight_diagnostics()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var outcome = new ValidationOutcome(
            true,
            new[] { new Diagnostic("E1", "container is empty", true), new Diagnostic("W1", "cosmetic", false) },
            null, null, false);
        var controller = Build(ui, new StubReader(), new StubOrchestrator(outcome));
        await controller.ActivateAsync();
        controller.OpenContainer();

        await controller.ValidateAsync();

        Assert.Contains(ui.Errors, e => e.Contains("container is empty"));
        Assert.DoesNotContain(ui.Errors, e => e.Contains("cosmetic"));
    }

    [Fact]
    public async Task Validate_explains_a_report_that_is_not_ready_yet()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var outcome = new ValidationOutcome(false, Array.Empty<Diagnostic>(), "r42", null, false);
        var controller = Build(ui, new StubReader(), new StubOrchestrator(outcome));
        await controller.ActivateAsync();
        controller.OpenContainer();

        await controller.ValidateAsync();

        Assert.Contains(ui.Infos, i => i.Contains("r42") && i.Contains("not ready"));
    }

    [Fact]
    public async Task Validate_is_silent_when_cancelled()
    {
        var ui = new FakePluginUi { CancelProgress = true };
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var controller = Build(ui, new StubReader(), new StubOrchestrator());
        controller.OpenContainer();

        await controller.ValidateAsync();

        Assert.Empty(ui.Errors);
        Assert.Empty(ui.Infos);
    }

    [Fact]
    public async Task Validate_reports_a_server_error()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var controller = Build(ui, new StubReader(),
            new StubOrchestrator(throws: new RemoteValidationException("500 from the platform")));
        controller.OpenContainer();

        await controller.ValidateAsync();

        Assert.Contains(ui.Errors, e => e.Contains("500 from the platform"));
    }

    [Fact]
    public async Task Validate_reports_an_expired_session()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var controller = Build(ui, new StubReader(),
            new StubOrchestrator(throws: new AuthenticationException("no stored login")));
        controller.OpenContainer();

        await controller.ValidateAsync();

        Assert.Contains(ui.Errors, e => e.Contains("no stored login"));
    }

    [Fact]
    public async Task Validate_titles_the_progress_window_with_the_file_name()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("MyModule.mtp"));
        ui.SaveTargetPicks.Enqueue(Path_("report.pdf"));
        var controller = Build(ui, new StubReader(), new StubOrchestrator());
        controller.OpenContainer();

        await controller.ValidateAsync();

        Assert.Contains("MyModule.mtp", ui.LastProgressTitle);
        Assert.NotEmpty(ui.ProgressStatuses);
    }

    [Fact]
    public async Task Deactivation_forgets_the_remembered_container()
    {
        var ui = new FakePluginUi();
        ui.ContainerPicks.Enqueue(Path_("a.mtp"));
        var orchestrator = new StubOrchestrator();
        var controller = Build(ui, new StubReader(), orchestrator);
        await controller.ActivateAsync();
        controller.OpenContainer();

        controller.Deactivate();
        await controller.ValidateAsync();

        Assert.Equal(0, orchestrator.ValidateCount);
    }
}
