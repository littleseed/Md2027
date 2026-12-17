using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace Md2027.Services;

public class OpenapiProviderSettings
{
    public string Token { get; set; } = string.Empty;
    public bool UseSandbox { get; set; } = true;
}

public sealed class OpenapiClientService
{
    private readonly HttpClient _httpClient;
    private readonly OpenapiProviderSettings _settings;

    public OpenapiClientService(HttpClient httpClient, IOptions<OpenapiProviderSettings> options)
    {
        _httpClient = httpClient;
        _settings = options.Value;

        // Imposta l'autenticazione Bearer richiesta da Openapi.com
        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _settings.Token);
        _httpClient.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));
    }

    // Esempio 1: Invio SMS tramite il servizio SMS di Openapi.com (al posto di Twilio)
    public async Task<bool> SendSmsAsync(string phoneNumber, string text, string sender = "Info")
    {
        var baseUrl = _settings.UseSandbox
            ? "https://openapi.it"
            : "https://openapi.it";

        var payload = new
        {
            sender = sender,
            body = text,
            recipients = new[] { phoneNumber }
        };

        var response = await _httpClient.PostAsJsonAsync($"{baseUrl}/sms", payload);
        return response.IsSuccessStatusCode;
    }

    // Esempio 2: Chiamata generica GET a qualsiasi endpoint di Openapi.com (es. Imprese / Targhe / CAP)
    public async Task<T?> GetAsync<T>(string fullEndpointUrl)
    {
        return await _httpClient.GetFromJsonAsync<T>(fullEndpointUrl);
    }
}
