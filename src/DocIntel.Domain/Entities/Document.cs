using DocIntel.Domain.Enums;
using DocIntel.Domain.Exceptions;
using DocIntel.Domain.ValueObjects;

namespace DocIntel.Domain.Entities;

public sealed class Document
{
    public Guid Id { get; private set; }
    public string FileName { get; private set; } = default!;
    public string StoragePath { get; private set; } = default!;
    public DocumentType DocumentType { get; private set; }
    public ProcessingStatus Status { get; private set; }
    public string? RawText { get; private set; }
    public string? ExtractedJson { get; private set; }
    public double? Confidence { get; private set; }
    public string? LlmModel { get; private set; }
    public int LlmTokensUsed { get; private set; }
    public ValidationResult? Validation { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ProcessedAt { get; private set; }
    public int ProcessingAttempts { get; private set; }

    private Document() { } // EF Core

    public static Document Create(string fileName, string storagePath, DocumentType documentType)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            throw new DocumentDomainException("File name is required.");

        return new Document
        {
            Id = Guid.NewGuid(),
            FileName = fileName,
            StoragePath = storagePath,
            DocumentType = documentType,
            Status = ProcessingStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            ProcessingAttempts = 0
        };
    }

    public void MarkExtracting()
    {
        Status = ProcessingStatus.Extracting;
        ProcessingAttempts++;
    }

    public void SetRawText(string text)
    {
        RawText = text;
        Status = ProcessingStatus.Validating;
    }

    public void CompleteExtraction(
        string extractedJson, double confidence, string llmModel, int tokensUsed, ValidationResult validation)
    {
        ExtractedJson = extractedJson;
        Confidence = confidence;
        LlmModel = llmModel;
        LlmTokensUsed = tokensUsed;
        Validation = validation;
        Status = ProcessingStatus.Completed;
        ProcessedAt = DateTime.UtcNow;
    }

    public void MarkFailed(string reason)
    {
        FailureReason = reason;
        Status = ProcessingStatus.Failed;
        ProcessedAt = DateTime.UtcNow;
    }

    public void ResetForReprocessing()
    {
        Status = ProcessingStatus.Pending;
        ExtractedJson = null;
        Confidence = null;
        Validation = null;
        FailureReason = null;
        ProcessedAt = null;
    }

    public bool CanRetry(int maxAttempts = 3) => ProcessingAttempts < maxAttempts;
}
