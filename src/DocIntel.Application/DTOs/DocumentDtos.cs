using System.Text.Json;
using DocIntel.Domain.ValueObjects;

namespace DocIntel.Application.DTOs;

public sealed record DocumentResponse(
    Guid DocumentId,
    string FileName,
    string DocumentType,
    string Status,
    double? Confidence,
    JsonElement? ExtractedData,
    ValidationResultDto? ValidationResults,
    string? LlmModel,
    int TokensUsed,
    DateTime CreatedAt,
    DateTime? ProcessedAt,
    int ProcessingAttempts);

public sealed record ValidationResultDto(
    bool IsValid,
    List<string> Errors,
    List<string> Warnings);

public sealed record DocumentListResponse(
    List<DocumentSummary> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record DocumentSummary(
    Guid DocumentId,
    string FileName,
    string DocumentType,
    string Status,
    double? Confidence,
    DateTime CreatedAt,
    DateTime? ProcessedAt);
