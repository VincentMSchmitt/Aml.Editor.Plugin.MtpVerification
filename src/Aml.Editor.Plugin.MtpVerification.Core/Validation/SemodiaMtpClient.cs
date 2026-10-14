using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Aml.Editor.Plugin.MtpVerification.Core.Auth;

namespace Aml.Editor.Plugin.MtpVerification.Core.Validation;

/// <summary>
/// Talks to the Semodia MTP Platform's validation endpoints over a shared
/// <see cref="HttpClient"/>. A report that is accepted but still generating surfaces as
/// <see cref="ReportNotReadyException"/> so the caller can retry rather than fail.
/// </summary>
public sealed class SemodiaMtpClient : ISemodiaMtpClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;

    /// <summary>Creates the client over a shared <see cref="HttpClient"/>.</summary>
    /// <param name="http">
    /// The client to send on. Its <see cref="HttpClient.BaseAddress"/> supplies the service root,
    /// so this class only ever builds relative URLs. Owned by the caller, never disposed here.
    /// </param>
    public SemodiaMtpClient(HttpClient http) => _http = http;

    /// <inheritdoc />
    public async Task<string> ValidateAsync(Stream container, string fileName, string jwt, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        // The API accepts either a bare .aml file (application/xml) or an .mtp/.amlx zip
        // container (application/mtp) on this same endpoint — see the MIME type table at
        // dev.mtp.semodia.com/docs/validate-mtp/.
        var isBareAml = Path.GetExtension(fileName).Equals(".aml", StringComparison.OrdinalIgnoreCase);
        var contentType = isBareAml ? "application/xml" : "application/mtp";

        // Confirmed against the live API: a leading UTF-8 BOM before the XML declaration made
        // the validator reject an otherwise well-formed bare .aml with "does not have a valid
        // XML declaration or CAEXFile root element" — a very common export artifact from the
        // AML Editor itself. Only strips for the bare-.aml path; zip container bytes are never
        // touched here.
        if (isBareAml) container = await SkipLeadingUtf8BomAsync(container, ct).ConfigureAwait(false);

        var fileContent = new StreamContent(container);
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

    /// <inheritdoc />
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

    /// <summary>
    /// Buffers the stream fully and drops a leading UTF-8 BOM (EF BB BF) if present. Bare .aml
    /// uploads are XML text, not the multi-megabyte zip containers this client also handles, so
    /// buffering in memory is simple and safe — reading via a seek-and-restore instead would
    /// still require buffering for non-seekable callers anyway.
    /// </summary>
    private static async Task<Stream> SkipLeadingUtf8BomAsync(Stream stream, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, ct).ConfigureAwait(false);
        var bytes = buffer.ToArray();
        var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        var offset = hasBom ? 3 : 0;
        return new MemoryStream(bytes, offset, bytes.Length - offset, writable: false);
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
