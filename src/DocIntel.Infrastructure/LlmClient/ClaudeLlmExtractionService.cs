using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using DocIntel.Application.Interfaces;
using DocIntel.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocIntel.Infrastructure.LlmClient;

// ── Configuration ────────────────────────────────────────────
public sealed class LlmSettings
{
    public string Provider { get; set; } = "Anthropic";
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "claude-sonnet-4-20250514";
    public int MaxRetries { get; set; } = 3;
    public int MaxTokens { get; set; } = 4096;
}

// ── Implementation ───────────────────────────────────────────
public sealed class ClaudeLlmExtractionService : ILlmExtractionService
{
    private readonly HttpClient _httpClient;
    private readonly LlmSettings _settings;
    private readonly ILogger<ClaudeLlmExtractionService> _logger;

    public ClaudeLlmExtractionService(
        HttpClient httpClient,
        IOptions<LlmSettings> settings,
        ILogger<ClaudeLlmExtractionService> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;

        _httpClient.BaseAddress = new Uri("https://api.anthropic.com/");
        _httpClient.DefaultRequestHeaders.Add("x-api-key", _settings.ApiKey);
        _httpClient.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
    }

    public async Task<LlmExtractionResult> ExtractAsync(
        string documentText, DocumentType documentType, CancellationToken ct = default)
    {
        var systemPrompt = GetSystemPrompt(documentType);
        var userPrompt = BuildUserPrompt(documentText, documentType);

        var attempt = 0;
        while (true)
        {
            attempt++;
            try
            {
                return await CallAnthropicApi(systemPrompt, userPrompt, ct);
            }
            catch (Exception ex) when (attempt < _settings.MaxRetries)
            {
                var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt));
                _logger.LogWarning(ex, "LLM call attempt {Attempt} failed — retrying in {Delay}s",
                    attempt, delay.TotalSeconds);
                await Task.Delay(delay, ct);
            }
        }
    }

    private async Task<LlmExtractionResult> CallAnthropicApi(
        string systemPrompt, string userPrompt, CancellationToken ct)
    {
        var requestBody = new
        {
            model = _settings.Model,
            max_tokens = _settings.MaxTokens,
            system = systemPrompt,
            messages = new[]
            {
                new { role = "user", content = userPrompt }
            }
        };

        var json = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _httpClient.PostAsync("v1/messages", content, ct);
        var responseJson = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Anthropic API error {StatusCode}: {Body}",
                response.StatusCode, responseJson);
            throw new HttpRequestException(
                $"Anthropic API returned {response.StatusCode}: {responseJson}");
        }

        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;

        // Extract the text response
        var textContent = root.GetProperty("content")
            .EnumerateArray()
            .FirstOrDefault(c => c.GetProperty("type").GetString() == "text");

        var extractedText = textContent.GetProperty("text").GetString()
            ?? throw new InvalidOperationException("No text content in LLM response");

        // Parse usage
        var usage = root.GetProperty("usage");
        var inputTokens = usage.GetProperty("input_tokens").GetInt32();
        var outputTokens = usage.GetProperty("output_tokens").GetInt32();

        // Extract JSON from the response (handle markdown code blocks)
        var cleanJson = ExtractJsonFromResponse(extractedText);

        // Calculate confidence from the response
        var confidence = EstimateConfidence(cleanJson);

        return new LlmExtractionResult(
            cleanJson,
            confidence,
            _settings.Model,
            inputTokens + outputTokens);
    }

    private static string GetSystemPrompt(DocumentType documentType) =>
        $$"""
        You are a document data extraction specialist. Your job is to extract structured data from
        {{documentType}} documents with high accuracy.

        Rules:
        - Return ONLY valid JSON. No markdown, no explanations, no code blocks.
        - Use null for any field you cannot confidently extract.
        - Dates should be in ISO 8601 format (YYYY-MM-DD).
        - Currency amounts should be numbers, not strings.
        - Be precise — do not guess or hallucinate values.
        - If the document is unclear or illegible in parts, extract what you can and use null for the rest.
        """;

    private static string BuildUserPrompt(string documentText, DocumentType documentType) =>
        documentType switch
        {
            DocumentType.Invoice =>
                $$"""
                Extract structured data from this invoice. Return JSON matching this exact schema:
                {
                    "vendorName": "string or null",
                    "invoiceNumber": "string or null",
                    "date": "YYYY-MM-DD or null",
                    "dueDate": "YYYY-MM-DD or null",
                    "lineItems": [
                        { "description": "string", "quantity": number, "unitPrice": number, "total": number }
                    ],
                    "subtotal": number or null,
                    "tax": number or null,
                    "total": number or null,
                    "currency": "3-letter ISO code or null"
                }

                DOCUMENT TEXT:
                {{documentText}}
                """,

            DocumentType.Receipt =>
                $$"""
                Extract structured data from this receipt. Return JSON matching this exact schema:
                {
                    "merchantName": "string or null",
                    "date": "YYYY-MM-DD or null",
                    "time": "HH:MM or null",
                    "items": [
                        { "description": "string", "quantity": number, "price": number }
                    ],
                    "subtotal": number or null,
                    "tax": number or null,
                    "total": number or null,
                    "paymentMethod": "string or null",
                    "currency": "3-letter ISO code or null"
                }

                DOCUMENT TEXT:
                {{documentText}}
                """,

            DocumentType.KycDocument =>
                $$"""
                Extract structured data from this identity/KYC document. Return JSON matching this exact schema:
                {
                    "fullName": "string or null",
                    "dateOfBirth": "YYYY-MM-DD or null",
                    "documentNumber": "string or null",
                    "expiryDate": "YYYY-MM-DD or null",
                    "nationality": "string or null",
                    "documentSubType": "passport | national_id | drivers_license | other",
                    "issuingAuthority": "string or null",
                    "address": "string or null"
                }

                DOCUMENT TEXT:
                {{documentText}}
                """,

            _ => throw new ArgumentOutOfRangeException(nameof(documentType))
        };

    private static string ExtractJsonFromResponse(string response)
    {
        var trimmed = response.Trim();

        // Strip markdown code fences if present
        if (trimmed.StartsWith("```"))
        {
            var firstNewline = trimmed.IndexOf('\n');
            if (firstNewline > 0) trimmed = trimmed[(firstNewline + 1)..];
            if (trimmed.EndsWith("```")) trimmed = trimmed[..^3];
            trimmed = trimmed.Trim();
        }

        // Validate it's actual JSON
        using var doc = JsonDocument.Parse(trimmed);
        return trimmed;
    }

    private static double EstimateConfidence(string json)
    {
        // Simple heuristic: count non-null fields vs total fields
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var total = 0;
        var populated = 0;

        foreach (var prop in root.EnumerateObject())
        {
            total++;
            if (prop.Value.ValueKind != JsonValueKind.Null)
                populated++;
        }

        return total > 0 ? Math.Round((double)populated / total, 2) : 0;
    }
}
