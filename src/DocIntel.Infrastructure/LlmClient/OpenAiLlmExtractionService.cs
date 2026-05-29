using System.Text;
using System.Text.Json;
using DocIntel.Application.Interfaces;
using DocIntel.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocIntel.Infrastructure.LlmClient;

public sealed class OpenAiLlmExtractionService : ILlmExtractionService
{
    private readonly HttpClient _httpClient;
    private readonly LlmSettings _settings;
    private readonly ILogger<OpenAiLlmExtractionService> _logger;

    public OpenAiLlmExtractionService(
        HttpClient httpClient,
        IOptions<LlmSettings> settings,
        ILogger<OpenAiLlmExtractionService> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;

        _httpClient.BaseAddress = new Uri("https://api.openai.com/");
        _httpClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _settings.ApiKey);
    }

    public async Task<LlmExtractionResult> ExtractAsync(
        string documentText, DocumentType documentType, CancellationToken ct = default)
    {
        var model = string.IsNullOrEmpty(_settings.Model) || _settings.Model.StartsWith("claude")
            ? "gpt-4o"
            : _settings.Model;

        var requestBody = new
        {
            model,
            max_tokens = _settings.MaxTokens,
            response_format = new { type = "json_object" },
            messages = new object[]
            {
                new { role = "system", content = GetSystemPrompt(documentType) },
                new { role = "user", content = BuildUserPrompt(documentText, documentType) }
            }
        };

        var attempt = 0;
        while (true)
        {
            attempt++;
            try
            {
                var json = JsonSerializer.Serialize(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync("v1/chat/completions", content, ct);
                var responseJson = await response.Content.ReadAsStringAsync(ct);

                if (!response.IsSuccessStatusCode)
                    throw new HttpRequestException($"OpenAI API returned {response.StatusCode}: {responseJson}");

                using var doc = JsonDocument.Parse(responseJson);
                var root = doc.RootElement;

                var messageContent = root
                    .GetProperty("choices")[0]
                    .GetProperty("message")
                    .GetProperty("content")
                    .GetString()!;

                var usage = root.GetProperty("usage");
                var tokens = usage.GetProperty("total_tokens").GetInt32();

                // Validate JSON
                using var _ = JsonDocument.Parse(messageContent);

                return new LlmExtractionResult(messageContent, EstimateConfidence(messageContent), model, tokens);
            }
            catch (Exception ex) when (attempt < _settings.MaxRetries)
            {
                _logger.LogWarning(ex, "OpenAI call attempt {Attempt} failed — retrying", attempt);
                await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), ct);
            }
        }
    }

    private static string GetSystemPrompt(DocumentType type) =>
        $"You are a document extraction specialist. Extract structured data from {type} documents. " +
        "Return ONLY valid JSON. Use null for fields you cannot extract. Dates in ISO 8601.";

    private static string BuildUserPrompt(string text, DocumentType type) =>
        $"Extract structured data from this {type}:\n\n{text}";

    private static double EstimateConfidence(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var total = 0;
        var populated = 0;
        foreach (var prop in root.EnumerateObject())
        {
            total++;
            if (prop.Value.ValueKind != JsonValueKind.Null) populated++;
        }
        return total > 0 ? Math.Round((double)populated / total, 2) : 0;
    }
}
