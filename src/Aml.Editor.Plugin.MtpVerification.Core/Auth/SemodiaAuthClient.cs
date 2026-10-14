using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Aml.Editor.Plugin.MtpVerification.Core.Validation;

namespace Aml.Editor.Plugin.MtpVerification.Core.Auth;

/// <summary>
/// Talks to the Semodia MTP Platform's authentication endpoints over a shared
/// <see cref="HttpClient"/>. Translates HTTP failures into <see cref="AuthenticationException"/>
/// and <see cref="ValidationTokenException"/>, so callers never handle status codes themselves.
/// </summary>
public sealed class SemodiaAuthClient : ISemodiaAuthClient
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
    public SemodiaAuthClient(HttpClient http) => _http = http;

    /// <inheritdoc />
    public async Task<string> LoginAsync(string email, string password, CancellationToken ct)
    {
        // The documented contract uses GET with a JSON body for this endpoint (not POST).
        var payload = JsonSerializer.Serialize(new LoginRequestDto { UserMail = email, Password = password }, JsonOptions);
        using var request = new HttpRequestMessage(HttpMethod.Get, "userManagement/user/token")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };

        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        await ThrowForStatus(response, "Login", ct).ConfigureAwait(false);

        var body = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var dto = await JsonSerializer.DeserializeAsync<LoginResponseDto>(body, JsonOptions, ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(dto?.Token))
            throw new RemoteValidationException("Login returned an empty token.");
        return dto.Token;
    }

    /// <inheritdoc />
    public async Task<string> GetPlanNameAsync(string jwt, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "billing/plan/name");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);

        using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        try
        {
            await ThrowForStatus(response, "Plan lookup", ct).ConfigureAwait(false);
        }
        catch (AuthenticationException ex)
        {
            throw new AuthenticationException($"{ex.Message} | JWT payload: {DecodeJwtPayload(jwt)}");
        }

        var body = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var dto = await JsonSerializer.DeserializeAsync<PlanNameDto>(body, JsonOptions, ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(dto?.Name))
            throw new RemoteValidationException("Plan lookup returned an empty name.");
        return dto.Name;
    }

    private static async Task ThrowForStatus(HttpResponseMessage response, string action, CancellationToken ct)
    {
        var status = response.StatusCode;
        if ((int)status is >= 200 and < 300) return;

        var raw = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        var detail = raw[..Math.Min(raw.Length, 300)];

        switch ((int)status)
        {
            case 401: throw new AuthenticationException($"{action} failed: unauthorized. Server said: {detail}");
            default: throw new RemoteValidationException($"{action} failed: HTTP {(int)status}. {detail}");
        }
    }

    private static string DecodeJwtPayload(string jwt)
    {
        try
        {
            var parts = jwt.Split('.');
            if (parts.Length < 2) return "(not a JWT)";
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            switch (payload.Length % 4)
            {
                case 2: payload += "=="; break;
                case 3: payload += "="; break;
            }
            return Encoding.UTF8.GetString(Convert.FromBase64String(payload));
        }
        catch (Exception ex)
        {
            return $"(failed to decode: {ex.Message})";
        }
    }
}
