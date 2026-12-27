using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using TermostatAndroid.Model;

namespace TermostatAndroid.Service;

public class EspService
{
    private static readonly HttpClient SharedClient = new(new HttpClientHandler
    {
        AllowAutoRedirect = false
    }) { Timeout = TimeSpan.FromSeconds(2) };

    private readonly HttpClient _httpClient;

    public EspService(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? SharedClient;
    }

    private static Uri? Endpoint(string ipAddress, string path)
    {
        return EspContract.IsPrivateIPv4(ipAddress)
            ? new Uri($"http://{ipAddress}/{path}") : null;
    }

    public async Task<EspData?> GetEspData(string ipAddress, CancellationToken token = default)
    {
        var url = Endpoint(ipAddress, "api/data");
        if (url is null) return null;
        try
        {
            using var response = await _httpClient.GetAsync(url, token);
            if (!response.IsSuccessStatusCode) return null;
            var data = await response.Content.ReadFromJsonAsync(EspJsonContext.Default.EspData, token);
            return data is not null && EspContract.IsValid(data) ? data : null;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException or IOException)
        {
            return null;
        }
    }

    // No automatic retry: a lost response does not imply the command was not applied.
    public async Task<ControlResult> SetControl(string ipAddress, string expectedId,
        EspControl command, CancellationToken token = default)
    {
        var url = Endpoint(ipAddress, "api/control");
        if (url is null || string.IsNullOrWhiteSpace(expectedId) || !EspContract.IsValid(command))
            return new(ControlOutcome.Rejected);

        try
        {
            // ESP8266's local HTTP server expects a fixed-length JSON body.
            // JsonContent can use chunked transfer because its length is unknown.
            var payload = JsonSerializer.SerializeToUtf8Bytes(command, EspJsonContext.Default.EspControl);
            using var body = new ByteArrayContent(payload);
            body.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            body.Headers.ContentLength = payload.Length;

            using var response = await _httpClient.PostAsync(url, body, token);
            if (response.StatusCode == HttpStatusCode.BadRequest ||
                response.StatusCode == HttpStatusCode.Unauthorized ||
                response.StatusCode == HttpStatusCode.Forbidden)
            {
                EspControlResponse? rejected = null;
                try
                {
                    rejected = await response.Content.ReadFromJsonAsync(EspJsonContext.Default.EspControlResponse, token);
                }
                catch (Exception ex) when (ex is JsonException or NotSupportedException)
                {
                    // Preserve the rejection even if its body is not JSON.
                }

                rejected ??= new EspControlResponse();
                rejected.Error ??= $"HTTP {(int)response.StatusCode}";
                return new(ControlOutcome.Rejected, rejected);
            }
            if (!response.IsSuccessStatusCode)
                return new(ControlOutcome.Unconfirmed);

            var result = await response.Content.ReadFromJsonAsync(EspJsonContext.Default.EspControlResponse, token);
            if (result?.Success == false)
                return new(ControlOutcome.Rejected, result);
            return result is not null && EspContract.Confirms(result, expectedId, command)
                ? new(ControlOutcome.Applied, result)
                : new(ControlOutcome.Unconfirmed, result);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException or IOException)
        {
            return new(ControlOutcome.Unconfirmed);
        }
    }
}
