using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Aml.Editor.Plugin.MtpVerification.Core.Exceptions;
using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public sealed class SemodiaMtpClient : ISemodiaMtpClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;

    public SemodiaMtpClient(HttpClient http) => _http = http;

    public async Task<string> ValidateAsync(Stream container, string fileName, string jwt, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        var fileContent = new StreamContent(container);
        // The API accepts either a bare .aml file (application/xml) or an .mtp/.amlx zip
        // container (application/mtp) on this same endpoint — see the MIME type table at
        // dev.mtp.semodia.com/docs/validate-mtp/.
        var contentType = Path.GetExtension(fileName).Equals(".aml", StringComparison.OrdinalIgnoreCase)
            ? "application/xml"
            : "application/mtp";
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "mtpUpload", fileName);

        using var request = new HttpRequestMessage(HttpMethod.Post, "MtpValidator/validate")
        {
            Content = form
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);

        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        ThrowForStatus(response.StatusCode);

        var body = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var dto = await JsonSerializer.DeserializeAsync<ValidateResponseDto>(body, JsonOptions, ct)
                  .ConfigureAwait(false);
        if (string.IsNullOrEmpty(dto?.ReportId))
            throw new RemoteValidationException("Validator returned an empty response.");
        return dto.ReportId;
    }

    public async Task<byte[]> ExportReportAsync(string reportId, string jwt, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"MtpValidator/report/{reportId}/export?format=pdf");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);

        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new ReportNotReadyException(reportId);
        ThrowForStatus(response.StatusCode);

        return await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
    }

    private static void ThrowForStatus(HttpStatusCode status)
    {
        switch ((int)status)
        {
            case >= 200 and < 300: return;
            case 401: throw new AuthenticationException("Session expired or not signed in.");
            case 402: throw new ValidationTokenException("Insufficient validation tokens.");
            default: throw new RemoteValidationException($"Validator returned HTTP {(int)status}.");
        }
    }
}
