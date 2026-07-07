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

    public async Task<ValidationResultDto> ValidateAsync(
        Stream container, string fileName, string apiKey, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        var fileContent = new StreamContent(container);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/mtp");
        form.Add(fileContent, "mtpUpload", fileName);

        using var request = new HttpRequestMessage(HttpMethod.Post, "MtpValidator/validate")
        {
            Content = form
        };
        request.Headers.Add("x-api-key", apiKey);

        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        ThrowForStatus(response.StatusCode);

        var body = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var dto = await JsonSerializer.DeserializeAsync<ValidationResultDto>(body, JsonOptions, ct)
                  .ConfigureAwait(false);
        return dto ?? throw new RemoteValidationException("Validator returned an empty response.");
    }

    public async Task<bool> VerifyKeyAsync(string apiKey, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "Ping/key");
        request.Headers.Add("x-api-key", apiKey);
        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.Unauthorized) return false;
        return response.IsSuccessStatusCode;
    }

    private static void ThrowForStatus(HttpStatusCode status)
    {
        switch ((int)status)
        {
            case 200: return;
            case 401: throw new AuthenticationException("Invalid or missing API key.");
            case 402: throw new ValidationTokenException("Insufficient validation tokens.");
            case >= 200 and < 300: return;
            default: throw new RemoteValidationException($"Validator returned HTTP {(int)status}.");
        }
    }
}
