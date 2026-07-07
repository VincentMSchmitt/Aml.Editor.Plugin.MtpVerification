using Aml.Editor.Plugin.MtpVerification.Core.Exceptions;
using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public sealed class ValidationOrchestrator : IValidationOrchestrator
{
    private static readonly ValidationSummary EmptySummary = new(0, 0, 0, 0, 0);

    private readonly ILocalPreflightValidator _preflight;
    private readonly ISemodiaMtpClient _client;
    private readonly IValidationReportMapper _mapper;
    private readonly ISecretStore _secrets;

    public ValidationOrchestrator(
        ILocalPreflightValidator preflight,
        ISemodiaMtpClient client,
        IValidationReportMapper mapper,
        ISecretStore secrets)
    {
        _preflight = preflight;
        _client = client;
        _mapper = mapper;
        _secrets = secrets;
    }

    public async Task<ValidationOutcome> ValidateAsync(string containerPath, CancellationToken ct)
    {
        var preflight = _preflight.Validate(containerPath);
        if (preflight.HasBlockingErrors)
        {
            return new ValidationOutcome(true, preflight.Diagnostics,
                Array.Empty<ViolationRow>(), EmptySummary);
        }

        var apiKey = _secrets.GetApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new AuthenticationException("No API key configured. Open Settings to add one.");

        await using var stream = File.OpenRead(containerPath);
        var dto = await _client
            .ValidateAsync(stream, Path.GetFileName(containerPath), apiKey, ct)
            .ConfigureAwait(false);

        var (rows, summary) = _mapper.Map(dto);
        return new ValidationOutcome(false, preflight.Diagnostics, rows, summary);
    }
}
