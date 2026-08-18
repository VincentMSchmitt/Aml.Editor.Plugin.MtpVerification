using Aml.Editor.Plugin.MtpVerification.Core.Auth;
using Aml.Editor.Plugin.MtpVerification.Core.Containers;
using Aml.Editor.Plugin.MtpVerification.Core.Credentials;
using Aml.Editor.Plugin.MtpVerification.Core.Settings;
using Aml.Editor.Plugin.MtpVerification.Core.Tests.Fakes;
using Aml.Editor.Plugin.MtpVerification.Core.Validation;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class MtpPluginControllerActivationTests
{
    private sealed class StubReader : IMtpContainerReader
    {
        public MtpContext Read(string p) => new(p, "Module", "1.0", "3.0", 2);
        public string ExtractEmbeddedAml(string p) => p + ".aml";
        public bool IsBareAmlFile(string p) => p.EndsWith(".aml", StringComparison.OrdinalIgnoreCase);
    }

    private sealed class StubPreflight : ILocalPreflightValidator
    {
        public PreflightResult Validate(string containerPath) => new(Array.Empty<Diagnostic>());
    }

    private sealed class StubOrchestrator : IValidationOrchestrator
    {
        public int ResetCount { get; private set; }

        public Task<ValidationOutcome> ValidateAsync(string containerPath, CancellationToken ct)
            => Task.FromResult(new ValidationOutcome(false, Array.Empty<Diagnostic>(), "r1", new byte[] { 1 }, false));

        public void ResetSession() => ResetCount++;
    }

    private sealed class StubAuth(bool fails = false, bool unreachable = false, Task<string>? planTask = null)
        : ISemodiaAuthClient
    {
        public int LoginCount { get; private set; }
        public int PlanCallCount { get; private set; }

        public Task<string> LoginAsync(string email, string password, CancellationToken ct)
        {
            LoginCount++;
            if (unreachable) throw new RemoteValidationException("service down");
            if (fails) throw new AuthenticationException("bad login");
            return Task.FromResult("jwt");
        }

        public Task<string> GetPlanNameAsync(string jwt, CancellationToken ct)
        {
            PlanCallCount++;
            return planTask ?? Task.FromResult("Personal Pro");
        }
    }

    /// <summary>Polls until <paramref name="condition"/> is true, for asserting on a fire-and-forget continuation.</summary>
    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 2000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Condition was never met.");
            await Task.Delay(5);
        }
    }

    private static MtpPluginController Build(
        FakePluginUi ui,
        InMemorySettingsStore settings,
        ICredentialStore credentials,
        ISemodiaAuthClient auth,
        IValidationOrchestrator? orchestrator = null) =>
        new(new StubPreflight(), new StubReader(), orchestrator ?? new StubOrchestrator(), credentials, auth, settings, ui);

    private static InMemoryCredentialStore StoreWith(string email = "a@b.c", string password = "pw")
    {
        var store = new InMemoryCredentialStore();
        store.Set(new StoredCredential(email, password));
        return store;
    }

    [Fact]
    public async Task Activation_opens_onboarding_every_time_by_default()
    {
        var ui = new FakePluginUi();
        var settings = new InMemorySettingsStore();
        var controller = Build(ui, settings, new InMemoryCredentialStore(), new StubAuth());

        await controller.ActivateAsync();
        controller.Deactivate();
        await controller.ActivateAsync();

        Assert.Equal(2, ui.OnboardingOpenCount);
        Assert.False(settings.Current.DontShowOnboardingAgain);
    }

    [Fact]
    public async Task Activation_does_not_open_onboarding_once_the_user_opted_out()
    {
        var ui = new FakePluginUi();
        var settings = new InMemorySettingsStore { Current = new PluginSettings { DontShowOnboardingAgain = true } };
        var controller = Build(ui, settings, new InMemoryCredentialStore(), new StubAuth());

        await controller.ActivateAsync();

        Assert.Equal(0, ui.OnboardingOpenCount);
    }

    [Fact]
    public async Task Activation_enables_open_and_settings_but_not_validate_without_credentials()
    {
        var controller = Build(new FakePluginUi(), new InMemorySettingsStore(),
            new InMemoryCredentialStore(), new StubAuth());

        await controller.ActivateAsync();

        Assert.True(controller.IsActive);
        Assert.True(controller.CanOpen);
        Assert.False(controller.IsLoggedIn);
        Assert.False(controller.CanValidate);
    }

    [Fact]
    public async Task Auto_login_succeeds_but_validation_stays_disabled_until_a_container_is_open()
    {
        var auth = new StubAuth();
        var ui = new FakePluginUi();
        var controller = Build(ui, new InMemorySettingsStore(), StoreWith(), auth);

        await controller.ActivateAsync();

        Assert.Equal(1, auth.LoginCount);
        Assert.True(controller.IsLoggedIn);
        Assert.False(controller.CanValidate);

        ui.ContainerPicks.Enqueue("a.mtp");
        controller.OpenContainer();

        Assert.True(controller.CanValidate);
    }

    [Fact]
    public async Task Auto_login_is_skipped_when_nothing_is_stored()
    {
        var auth = new StubAuth();
        var ui = new FakePluginUi();
        var controller = Build(ui, new InMemorySettingsStore(), new InMemoryCredentialStore(), auth);

        await controller.ActivateAsync();

        Assert.Equal(0, auth.LoginCount);
        Assert.Equal(0, ui.AskOpenSettingsCount);
    }

    [Fact]
    public async Task Failed_auto_login_offers_settings_and_opens_them_when_accepted()
    {
        var ui = new FakePluginUi { AnswerOpenSettings = true };
        var controller = Build(ui, new InMemorySettingsStore(), StoreWith(), new StubAuth(fails: true));

        await controller.ActivateAsync();

        Assert.Equal(1, ui.AskOpenSettingsCount);
        Assert.Contains("invalid email or password", ui.LastAskMessage);
        Assert.Equal(1, ui.SettingsOpenCount);
        Assert.False(controller.CanValidate);
    }

    [Fact]
    public async Task Declining_the_settings_offer_leaves_settings_closed()
    {
        var ui = new FakePluginUi { AnswerOpenSettings = false };
        var controller = Build(ui, new InMemorySettingsStore(), StoreWith(), new StubAuth(fails: true));

        await controller.ActivateAsync();

        Assert.Equal(0, ui.SettingsOpenCount);
    }

    [Fact]
    public async Task An_unreachable_service_reports_a_different_reason()
    {
        var ui = new FakePluginUi();
        var controller = Build(ui, new InMemorySettingsStore(), StoreWith(), new StubAuth(unreachable: true));

        await controller.ActivateAsync();

        Assert.Contains("could not be reached", ui.LastAskMessage);
    }

    [Fact]
    public async Task Deactivation_clears_the_session_and_closes_transient_windows()
    {
        var ui = new FakePluginUi();
        var orchestrator = new StubOrchestrator();
        var controller = Build(ui, new InMemorySettingsStore(), StoreWith(), new StubAuth(), orchestrator);
        await controller.ActivateAsync();

        controller.Deactivate();

        Assert.False(controller.IsActive);
        Assert.False(controller.IsLoggedIn);
        Assert.False(controller.CanOpen);
        Assert.False(controller.CanValidate);
        Assert.Equal(1, orchestrator.ResetCount);
        Assert.Equal(1, ui.CloseTransientCount);
    }

    [Fact]
    public async Task State_changes_are_announced()
    {
        var controller = Build(new FakePluginUi(), new InMemorySettingsStore(), StoreWith(), new StubAuth());
        var raised = 0;
        controller.StateChanged += (_, _) => raised++;

        await controller.ActivateAsync();
        controller.Deactivate();

        Assert.True(raised >= 2);
    }

    [Fact]
    public void Toggles_write_through_to_the_settings_store()
    {
        var settings = new InMemorySettingsStore();
        var controller = Build(new FakePluginUi(), settings, new InMemoryCredentialStore(), new StubAuth());

        controller.OpenPdfAfterSave = false;
        controller.DontShowOnboardingAgain = true;

        Assert.False(settings.Current.OpenPdfAfterSave);
        Assert.True(settings.Current.DontShowOnboardingAgain);
        Assert.Equal(2, settings.SaveCount);
    }

    [Fact]
    public void A_failing_settings_save_is_reported_not_thrown()
    {
        var ui = new FakePluginUi();
        var settings = new InMemorySettingsStore { SaveThrows = new IOException("disk full") };
        var controller = Build(ui, settings, new InMemoryCredentialStore(), new StubAuth());

        controller.OpenPdfAfterSave = false;

        Assert.Contains(ui.Errors, e => e.Contains("disk full"));
    }

    [Fact]
    public async Task Signing_in_through_settings_enables_validation_once_a_container_is_open()
    {
        var credentials = new InMemoryCredentialStore();
        var ui = new FakePluginUi();
        var controller = Build(ui, new InMemorySettingsStore(), credentials, new StubAuth());
        await controller.ActivateAsync();

        var outcome = await controller.SaveAndVerifyAsync("a@b.c", "pw");

        Assert.True(outcome.Success);
        Assert.Contains("Personal Pro", outcome.Message);
        Assert.False(controller.CanValidate);
        Assert.NotNull(credentials.Get());

        ui.ContainerPicks.Enqueue("a.mtp");
        controller.OpenContainer();

        Assert.True(controller.CanValidate);
    }

    [Fact]
    public async Task A_rejected_sign_in_leaves_validation_disabled()
    {
        var controller = Build(new FakePluginUi(), new InMemorySettingsStore(),
            new InMemoryCredentialStore(), new StubAuth(fails: true));
        await controller.ActivateAsync();

        var outcome = await controller.SaveAndVerifyAsync("a@b.c", "wrong");

        Assert.False(outcome.Success);
        Assert.False(controller.CanValidate);
    }

    [Fact]
    public async Task Clearing_credentials_signs_the_user_out()
    {
        var credentials = StoreWith();
        var ui = new FakePluginUi();
        var controller = Build(ui, new InMemorySettingsStore(), credentials, new StubAuth());
        await controller.ActivateAsync();
        ui.ContainerPicks.Enqueue("a.mtp");
        controller.OpenContainer();
        Assert.True(controller.CanValidate); // sanity: enabled before sign-out

        var outcome = controller.ClearCredentials();

        Assert.True(outcome.Success);
        Assert.Null(credentials.Get());
        Assert.False(controller.IsLoggedIn);
        Assert.False(controller.CanValidate);
    }

    [Fact]
    public async Task Auto_login_reaches_logged_in_with_the_plan_name_eventually()
    {
        var controller = Build(new FakePluginUi(), new InMemorySettingsStore(), StoreWith(), new StubAuth());

        await controller.ActivateAsync();

        Assert.Equal(AuthState.LoggedIn, controller.AuthState);
        Assert.Contains("Personal Pro", controller.AuthMessage);
        Assert.Equal("Personal Pro", controller.PlanName);
    }

    [Fact]
    public async Task Auto_login_shows_logged_in_before_the_plan_name_arrives_then_live_updates()
    {
        var planTcs = new TaskCompletionSource<string>();
        var auth = new StubAuth(planTask: planTcs.Task);
        var ui = new FakePluginUi();
        var controller = Build(ui, new InMemorySettingsStore(), StoreWith(), auth);
        var raisedAfterPlanArrived = 0;

        await controller.ActivateAsync();

        Assert.Equal(AuthState.LoggedIn, controller.AuthState);
        Assert.Null(controller.PlanName);
        Assert.False(controller.CanValidate);

        ui.ContainerPicks.Enqueue("a.mtp");
        controller.OpenContainer();
        Assert.True(controller.CanValidate);

        controller.StateChanged += (_, _) => raisedAfterPlanArrived++;
        planTcs.SetResult("Enterprise");
        await WaitUntilAsync(() => controller.PlanName is not null);

        Assert.Equal("Enterprise", controller.PlanName);
        Assert.Contains("Enterprise", controller.AuthMessage);
        Assert.True(raisedAfterPlanArrived >= 1);
    }

    [Fact]
    public async Task A_sign_out_racing_the_plan_fetch_is_not_overwritten_by_it()
    {
        var planTcs = new TaskCompletionSource<string>();
        var credentials = StoreWith();
        var auth = new StubAuth(planTask: planTcs.Task);
        var controller = Build(new FakePluginUi(), new InMemorySettingsStore(), credentials, auth);
        await controller.ActivateAsync();

        controller.ClearCredentials();
        planTcs.SetResult("Enterprise");
        await Task.Delay(50); // give the stale continuation a chance to run, if it were going to

        Assert.Equal(AuthState.NoAccount, controller.AuthState);
        Assert.Null(controller.PlanName);
    }

    [Fact]
    public async Task Failed_auto_login_reaches_the_error_state()
    {
        var controller = Build(new FakePluginUi { AnswerOpenSettings = false }, new InMemorySettingsStore(),
            StoreWith(), new StubAuth(fails: true));

        await controller.ActivateAsync();

        Assert.Equal(AuthState.Error, controller.AuthState);
        Assert.Contains("invalid email or password", controller.AuthMessage);
    }

    [Fact]
    public async Task A_rejected_sign_in_reaches_the_error_state()
    {
        var controller = Build(new FakePluginUi(), new InMemorySettingsStore(),
            new InMemoryCredentialStore(), new StubAuth(fails: true));
        await controller.ActivateAsync();

        await controller.SaveAndVerifyAsync("a@b.c", "wrong");

        Assert.Equal(AuthState.Error, controller.AuthState);
        Assert.Contains("invalid email or password", controller.AuthMessage);
    }

    [Fact]
    public async Task Clearing_credentials_reaches_the_no_account_state()
    {
        var controller = Build(new FakePluginUi(), new InMemorySettingsStore(), StoreWith(), new StubAuth());
        await controller.ActivateAsync();

        controller.ClearCredentials();

        Assert.Equal(AuthState.NoAccount, controller.AuthState);
        Assert.Null(controller.PlanName);
    }

    [Fact]
    public void A_fresh_controller_with_no_stored_credentials_starts_at_the_no_account_state()
    {
        var controller = Build(new FakePluginUi(), new InMemorySettingsStore(), new InMemoryCredentialStore(), new StubAuth());

        Assert.Equal(AuthState.NoAccount, controller.AuthState);
        Assert.Null(controller.PlanName);
        Assert.Null(controller.AuthMessage);
    }
}
