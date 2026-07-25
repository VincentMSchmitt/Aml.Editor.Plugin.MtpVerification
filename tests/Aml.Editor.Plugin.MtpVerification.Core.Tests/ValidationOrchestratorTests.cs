using Aml.Editor.Plugin.MtpVerification.Core.Exceptions;
using Aml.Editor.Plugin.MtpVerification.Core.Models;
using Aml.Editor.Plugin.MtpVerification.Core.Services;
using Aml.Editor.Plugin.MtpVerification.Core.Tests.Fakes;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class ValidationOrchestratorTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), "orch-" + Guid.NewGuid() + ".mtp");
    public ValidationOrchestratorTests() => File.WriteAllText(_file, "content");
    public void Dispose() { try { File.Delete(_file); } catch { } }

    private static Task NoDelay(int seconds, CancellationToken ct) => Task.CompletedTask;

    private sealed class StubPreflight(bool blocking) : ILocalPreflightValidator
    {
        public PreflightResult Validate(string p) => new(new[]
        {
            new Diagnostic(blocking ? "X" : "Y", "msg", blocking)
        });
    }

    private sealed class StubAuthClient(string planName = "Personal Pro", int failLoginTimes = 0, int failPlanNameTimes = 0) : ISemodiaAuthClient
    {
        private int _loginAttempts;
        private int _planNameAttempts;
        public int LoginCallCount { get; private set; }
        public int GetPlanNameCallCount { get; private set; }

        public Task<string> LoginAsync(string email, string password, CancellationToken ct)
        {
            LoginCallCount++;
            _loginAttempts++;
            if (_loginAttempts <= failLoginTimes)
                throw new AuthenticationException("bad login");
            return Task.FromResult($"jwt-{_loginAttempts}");
        }

        public Task<string> GetPlanNameAsync(string jwt, CancellationToken ct)
        {
            GetPlanNameCallCount++;
            _planNameAttempts++;
            if (_planNameAttempts <= failPlanNameTimes)
                throw new InvalidOperationException("transient plan-name lookup failure");
            return Task.FromResult(planName);
        }
    }

    private sealed class StubClient(string reportId, int notReadyAttempts, byte[]? pdf) : ISemodiaMtpClient
    {
        private int _exportAttempts;

        public Task<string> ValidateAsync(Stream s, string f, string jwt, CancellationToken ct)
            => Task.FromResult(reportId);

        public Task<byte[]> ExportReportAsync(string id, string jwt, CancellationToken ct)
        {
            _exportAttempts++;
            if (_exportAttempts <= notReadyAttempts)
                throw new ReportNotReadyException(id);
            return Task.FromResult(pdf ?? Array.Empty<byte>());
        }
    }

    private sealed class FlakyOnceClient(string reportId, byte[] pdf) : ISemodiaMtpClient
    {
        private int _validateAttempts;

        public Task<string> ValidateAsync(Stream s, string f, string jwt, CancellationToken ct)
        {
            _validateAttempts++;
            if (_validateAttempts == 1) throw new AuthenticationException("expired");
            return Task.FromResult(reportId);
        }

        public Task<byte[]> ExportReportAsync(string id, string jwt, CancellationToken ct) => Task.FromResult(pdf);
    }

    [Fact]
    public async Task Validate_PreflightBlocks_ShortCircuits()
    {
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: true),
            new StubAuthClient(),
            new StubClient("r1", 0, new byte[] { 1 }),
            new InMemoryCredentialStore(),
            NoDelay);

        var outcome = await sut.ValidateAsync(_file, CancellationToken.None);

        Assert.True(outcome.PreflightBlocked);
        Assert.Null(outcome.ReportId);
        Assert.Null(outcome.PdfBytes);
    }

    [Fact]
    public async Task Validate_NoCredentials_ThrowsAuthentication()
    {
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: false),
            new StubAuthClient(),
            new StubClient("r1", 0, new byte[] { 1 }),
            new InMemoryCredentialStore(),   // empty
            NoDelay);

        await Assert.ThrowsAsync<AuthenticationException>(
            () => sut.ValidateAsync(_file, CancellationToken.None));
    }

    [Fact]
    public async Task Validate_Success_ReturnsReportAndPdf()
    {
        var credentials = new InMemoryCredentialStore();
        credentials.SetCredentials(new Credentials("user@example.com", "pw"));
        var pdfBytes = new byte[] { 1, 2, 3 };
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: false),
            new StubAuthClient(planName: "Personal Free"),
            new StubClient("r1", notReadyAttempts: 0, pdfBytes),
            credentials,
            NoDelay);

        var outcome = await sut.ValidateAsync(_file, CancellationToken.None);

        Assert.False(outcome.PreflightBlocked);
        Assert.Equal("r1", outcome.ReportId);
        Assert.Equal(pdfBytes, outcome.PdfBytes);
        Assert.True(outcome.IsRedacted);
    }

    [Fact]
    public async Task Validate_ReportNotReadyWithinBackoff_EventuallySucceeds()
    {
        var credentials = new InMemoryCredentialStore();
        credentials.SetCredentials(new Credentials("user@example.com", "pw"));
        var pdfBytes = new byte[] { 9 };
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: false),
            new StubAuthClient(),
            new StubClient("r1", notReadyAttempts: 3, pdfBytes),
            credentials,
            NoDelay);

        var outcome = await sut.ValidateAsync(_file, CancellationToken.None);

        Assert.Equal(pdfBytes, outcome.PdfBytes);
    }

    [Fact]
    public async Task Validate_ReportNeverReady_ReturnsOutcomeWithoutPdf()
    {
        var credentials = new InMemoryCredentialStore();
        credentials.SetCredentials(new Credentials("user@example.com", "pw"));
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: false),
            new StubAuthClient(),
            new StubClient("r1", notReadyAttempts: 100, null),
            credentials,
            NoDelay);

        var outcome = await sut.ValidateAsync(_file, CancellationToken.None);

        Assert.Equal("r1", outcome.ReportId);
        Assert.Null(outcome.PdfBytes);
    }

    [Fact]
    public async Task Validate_401OnValidate_RelogsInOnceAndRetries()
    {
        var credentials = new InMemoryCredentialStore();
        credentials.SetCredentials(new Credentials("user@example.com", "pw"));
        var authClient = new StubAuthClient();
        var client = new FlakyOnceClient("r1", new byte[] { 1 });
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: false), authClient, client, credentials, NoDelay);

        var outcome = await sut.ValidateAsync(_file, CancellationToken.None);

        Assert.Equal("r1", outcome.ReportId);
        Assert.Equal(2, authClient.LoginCallCount); // initial login + relogin after 401
    }

    [Fact]
    public async Task Validate_CalledTwice_CachesPlanNameLookupWithinSameJwtSession()
    {
        var credentials = new InMemoryCredentialStore();
        credentials.SetCredentials(new Credentials("user@example.com", "pw"));
        var authClient = new StubAuthClient(planName: "Personal Free");
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: false),
            authClient,
            new StubClient("r1", 0, new byte[] { 1 }),
            credentials,
            NoDelay);

        var outcome1 = await sut.ValidateAsync(_file, CancellationToken.None);
        var outcome2 = await sut.ValidateAsync(_file, CancellationToken.None);

        Assert.True(outcome1.IsRedacted);
        Assert.True(outcome2.IsRedacted);
        Assert.Equal(1, authClient.GetPlanNameCallCount); // fetched once per session, not per call
    }

    [Fact]
    public async Task Validate_PlanNameLookupFailsFirstTime_RetriedOnNextValidateCall()
    {
        var credentials = new InMemoryCredentialStore();
        credentials.SetCredentials(new Credentials("user@example.com", "pw"));
        // First GetPlanNameAsync call throws (transient failure); second succeeds.
        var authClient = new StubAuthClient(planName: "Personal Free", failPlanNameTimes: 1);
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: false),
            authClient,
            new StubClient("r1", 0, new byte[] { 1 }),
            credentials,
            NoDelay);

        var outcome1 = await sut.ValidateAsync(_file, CancellationToken.None);
        var outcome2 = await sut.ValidateAsync(_file, CancellationToken.None);

        Assert.False(outcome1.IsRedacted); // best-effort fallback on failure — not cached
        Assert.True(outcome2.IsRedacted);  // retried and succeeded on the next call
        Assert.Equal(2, authClient.GetPlanNameCallCount);
    }

    [Fact]
    public async Task Validate_401TriggersRelogin_ClearsCachedRedactionForNewSession()
    {
        var credentials = new InMemoryCredentialStore();
        credentials.SetCredentials(new Credentials("user@example.com", "pw"));
        var authClient = new StubAuthClient(planName: "Personal Free");
        var client = new FlakyOnceClient("r1", new byte[] { 1 });
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: false), authClient, client, credentials, NoDelay);

        // First call: TryIsRedactedAsync caches IsRedacted=true, then FlakyOnceClient's
        // 401 on the export/validate step triggers a relogin, which must clear the
        // cached redaction status since it belongs to the (now-replaced) JWT session.
        var outcome1 = await sut.ValidateAsync(_file, CancellationToken.None);
        Assert.True(outcome1.IsRedacted);
        Assert.Equal(1, authClient.GetPlanNameCallCount);

        // Second call: because the relogin cleared the cache, the plan name is re-fetched
        // rather than reusing a stale value from the previous JWT session.
        var outcome2 = await sut.ValidateAsync(_file, CancellationToken.None);
        Assert.True(outcome2.IsRedacted);
        Assert.Equal(2, authClient.GetPlanNameCallCount); // re-fetched after cache was cleared by relogin
    }

    [Fact]
    public async Task ResetSession_ForcesReLoginOnNextValidate()
    {
        var credentials = new InMemoryCredentialStore();
        credentials.SetCredentials(new Credentials("user@example.com", "pw"));
        var authClient = new StubAuthClient();
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: false),
            authClient,
            new StubClient("r1", notReadyAttempts: 0, new byte[] { 1 }),
            credentials,
            NoDelay);

        await sut.ValidateAsync(_file, CancellationToken.None);
        Assert.Equal(1, authClient.LoginCallCount);

        sut.ResetSession();
        await sut.ValidateAsync(_file, CancellationToken.None);

        Assert.Equal(2, authClient.LoginCallCount);
    }
}
