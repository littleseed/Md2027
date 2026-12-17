using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Md2027.Services;

public enum SmsSendMode
{
    Standard,
    Otp
}

public class OpenapiSmsSettings
{
    public string Token { get; set; } = string.Empty;
    public string Sender { get; set; } = "Openapi";
    public bool UseSandbox { get; set; } = true;
    public bool DryRun { get; set; } = false;
    public SmsSendMode Mode { get; set; } = SmsSendMode.Standard;
    public OpenapiOtpSettings Otp { get; set; } = new();
}

public class OpenapiOtpSettings
{
    public int Length { get; set; } = 5;
    public bool Alphanumeric { get; set; } = false;
    public int CacheSeconds { get; set; } = 0;
    public bool AntiPumping { get; set; } = false;
    public bool FailOnMultipleMessages { get; set; } = false;
}

public sealed class SmsSendResult
{
    public bool Success { get; init; }

    /// <summary>
    /// Populated only when the send was performed in OTP mode: the code generated and sent by the provider.
    /// </summary>
    public string? Otp { get; init; }
}

public interface ISmsSender
{
    Task<bool> SendSmsAsync(string number, string message);

    Task<SmsSendResult> SendOtpAsync(string number);
}

public sealed class OpenapiSmsSender : ISmsSender
{
    private readonly HttpClient _httpClient;
    private readonly OpenapiSmsSettings _settings;
    private readonly ILogger<OpenapiSmsSender> _logger;

    public OpenapiSmsSender(
        HttpClient httpClient,
        IOptions<OpenapiSmsSettings> options,
        ILogger<OpenapiSmsSender> logger)
    {
        _httpClient = httpClient;
        _settings = options.Value;
        _logger = logger;

        var baseAddress = _settings.UseSandbox
            ? "https://openapi.com"
            : "https://sms.openapi.com/";

        _httpClient.BaseAddress = new Uri(baseAddress);
        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _settings.Token);
    }

    public async Task<bool> SendSmsAsync(string number, string message)
    {
        if (_settings.Mode == SmsSendMode.Otp)
        {
            var result = await SendOtpAsync(number);
            return result.Success;
        }

        return await SendStandardMessageAsync(number, message);
    }

    public Task<SmsSendResult> SendOtpAsync(string number)
    {
        return SendOtpMessageAsync(number);
    }

    private async Task<bool> SendStandardMessageAsync(string number, string message)
    {
        var cleanedNumber = NormalizeNumber(number);

        // Usa /IT-messages per numeri italiani (+39), altrimenti /WW-messages (Worldwide)
        var endpoint = cleanedNumber.StartsWith("+39") ? "IT-messages" : "WW-messages";

        var payload = new OpenapiSmsRequest
        {
            Sender = _settings.Sender,
            Recipient = cleanedNumber,
            Message = message,
            Options = new OpenapiSmsOptions
            {
                DryRun = _settings.DryRun
            }
        };

        var response = await _httpClient.PostAsJsonAsync(endpoint, payload);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync();
            _logger.LogError("Errore invio SMS Openapi.com ({StatusCode}): {Error}", response.StatusCode, errorBody);
            return false;
        }

        return true;
    }

    private async Task<SmsSendResult> SendOtpMessageAsync(string number)
    {
        var cleanedNumber = NormalizeNumber(number);

        var payload = new OpenapiOtpRequest
        {
            Recipient = cleanedNumber,
            Alphanumeric = _settings.Otp.Alphanumeric,
            Length = _settings.Otp.Length,
            CacheSeconds = _settings.Otp.CacheSeconds,
            AntiPumping = _settings.Otp.AntiPumping,
            Options = new OpenapiOtpOptions
            {
                DryRun = _settings.DryRun,
                FailOnMultipleMessages = _settings.Otp.FailOnMultipleMessages
            }
        };

        var response = await _httpClient.PostAsJsonAsync("otp", payload);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync();
            _logger.LogError("Errore invio OTP Openapi.com ({StatusCode}): {Error}", response.StatusCode, errorBody);
            return new SmsSendResult { Success = false };
        }

        var result = await response.Content.ReadFromJsonAsync<OpenapiOtpResponse>();
        _logger.LogInformation("OTP inviato con id {OtpId} allo stato {State}", result?.Data?.Id, result?.Data?.State);

        return new SmsSendResult
        {
            Success = true,
            Otp = result?.Data?.Otp
        };
    }

    private static string NormalizeNumber(string number)
    {
        // Normalizza il numero in formato E.164 pulito (es. +393331234567)
        return number
            .Replace(" ", string.Empty)
            .Replace("-", string.Empty)
            .Replace("(", string.Empty)
            .Replace(")", string.Empty);
    }

    private sealed class OpenapiSmsRequest
    {
        [JsonPropertyName("sender")]
        public string? Sender { get; set; }

        [JsonPropertyName("recipient")]
        public string Recipient { get; set; } = string.Empty;

        [JsonPropertyName("message")]
        public string Message { get; set; } = string.Empty;

        [JsonPropertyName("options")]
        public OpenapiSmsOptions? Options { get; set; }
    }

    private sealed class OpenapiSmsOptions
    {
        [JsonPropertyName("dryRun")]
        public bool DryRun { get; set; }
    }

    private sealed class OpenapiOtpRequest
    {
        [JsonPropertyName("recipient")]
        public string Recipient { get; set; } = string.Empty;

        [JsonPropertyName("alphanumeric")]
        public bool Alphanumeric { get; set; }

        [JsonPropertyName("length")]
        public int Length { get; set; }

        [JsonPropertyName("cacheSeconds")]
        public int CacheSeconds { get; set; }

        [JsonPropertyName("antiPumping")]
        public bool AntiPumping { get; set; }

        [JsonPropertyName("options")]
        public OpenapiOtpOptions? Options { get; set; }
    }

    private sealed class OpenapiOtpOptions
    {
        [JsonPropertyName("dryRun")]
        public bool DryRun { get; set; }

        [JsonPropertyName("failOnMultipleMessages")]
        public bool FailOnMultipleMessages { get; set; }
    }

    private sealed class OpenapiOtpResponse
    {
        [JsonPropertyName("data")]
        public OpenapiOtpResponseData? Data { get; set; }
    }

    private sealed class OpenapiOtpResponseData
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("state")]
        public string? State { get; set; }

        [JsonPropertyName("recipient")]
        public string? Recipient { get; set; }

        [JsonPropertyName("isOtp")]
        public bool IsOtp { get; set; }

        [JsonPropertyName("otp")]
        public string? Otp { get; set; }
    }
}
