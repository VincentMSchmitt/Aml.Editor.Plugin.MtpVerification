using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Aml.Editor.Plugin.MtpVerification.Core.Exceptions;
using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public sealed class SemodiaAuthClient : ISemodiaAuthClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;

    public SemodiaAuthClient(HttpClient http) => _http = http;

    public async Task<string> LoginAsync(string email, string password, CancellationToken ct)
    {
        // The documented contract uses GET with a JSON body for this endpoint (not POST).
        var payload = JsonSerializer.Serialize(new LoginRequestDto { UserMail = email, Password = password }, JsonOptions);
        using var request = new HttpRequestMessage(HttpMethod.Get, "userManagement/user/token")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };

        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        ThrowForStatus(response.StatusCode, "Login");

        var body = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var jwt = await JsonSerializer.DeserializeAsync<string>(body, JsonOptions, ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(jwt))
            throw new RemoteValidationException("Login returned an empty token.");
        return jwt;
    }

    public async Task<string> GetPlanNameAsync(string jwt, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "billing/plan/name");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);

        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        ThrowForStatus(response.StatusCode, "Plan lookup");

        var body = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var dto = await JsonSerializer.DeserializeAsync<PlanNameDto>(body, JsonOptions, ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(dto?.Name))
            throw new RemoteValidationException("Plan lookup returned an empty name.");
        return dto.Name;
    }

    private static void ThrowForStatus(HttpStatusCode status, string action)
    {
        switch ((int)status)
        {
            case >= 200 and < 300: return;
            case 401: throw new AuthenticationException("Invalid email or password.");
            default: throw new RemoteValidationException($"{action} failed: HTTP {(int)status}.");
        }
    }
}
