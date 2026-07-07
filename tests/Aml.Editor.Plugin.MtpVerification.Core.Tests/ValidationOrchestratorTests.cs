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

    private sealed class StubPreflight(bool blocking) : ILocalPreflightValidator
    {
        public PreflightResult Validate(string p) => new(new[]
        {
            new Diagnostic(blocking ? "X" : "Y", "msg", blocking)
        });
    }

    private sealed class StubClient(ValidationResultDto dto) : ISemodiaMtpClient
    {
        public Task<ValidationResultDto> ValidateAsync(Stream s, string f, string k, CancellationToken ct)
            => Task.FromResult(dto);
        public Task<bool> VerifyKeyAsync(string k, CancellationToken ct) => Task.FromResult(true);
    }

    [Fact]
    public async Task Validate_PreflightBlocks_ShortCircuits()
    {
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: true),
            new StubClient(new ValidationResultDto()),
            new ValidationReportMapper(),
            new InMemorySecretStore());

        var outcome = await sut.ValidateAsync(_file, CancellationToken.None);

        Assert.True(outcome.PreflightBlocked);
        Assert.Empty(outcome.Rows);
    }

    [Fact]
    public async Task Validate_NoApiKey_ThrowsAuthentication()
    {
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: false),
            new StubClient(new ValidationResultDto()),
            new ValidationReportMapper(),
            new InMemorySecretStore());   // empty

        await Assert.ThrowsAsync<AuthenticationException>(
            () => sut.ValidateAsync(_file, CancellationToken.None));
    }

    [Fact]
    public async Task Validate_Success_ReturnsMappedRows()
    {
        var secrets = new InMemorySecretStore();
        secrets.SetApiKey("k");
        var dto = new ValidationResultDto
        {
            DetectedViolations = new()
            {
                new ViolationDto { Severity = "Error", RuleId = "R1", Message = "m" }
            }
        };
        var sut = new ValidationOrchestrator(
            new StubPreflight(blocking: false), new StubClient(dto),
            new ValidationReportMapper(), secrets);

        var outcome = await sut.ValidateAsync(_file, CancellationToken.None);

        Assert.False(outcome.PreflightBlocked);
        Assert.Single(outcome.Rows);
        Assert.Equal(1, outcome.Summary.Error);
    }
}
