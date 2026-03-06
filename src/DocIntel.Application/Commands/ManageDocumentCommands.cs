using System.Text.Json;
using DocIntel.Application.DTOs;
using DocIntel.Application.Interfaces;
using DocIntel.Application.Validators;
using MediatR;
using Microsoft.Extensions.Logging;

namespace DocIntel.Application.Commands;

// ── Reprocess ────────────────────────────────────────────────
public sealed record ReprocessDocumentCommand(Guid DocumentId) : IRequest<DocumentResponse?>;

public sealed class ReprocessDocumentCommandHandler(
    IDocumentRepository repository,
    IUnitOfWork unitOfWork,
    ILlmExtractionService llmService,
    ExtractionValidatorFactory validatorFactory,
    ILogger<ReprocessDocumentCommandHandler> logger)
    : IRequestHandler<ReprocessDocumentCommand, DocumentResponse?>
{
    public async Task<DocumentResponse?> Handle(ReprocessDocumentCommand request, CancellationToken ct)
    {
        var document = await repository.GetByIdAsync(request.DocumentId, ct);
        if (document is null) return null;

        if (string.IsNullOrWhiteSpace(document.RawText))
        {
            logger.LogWarning("Cannot reprocess document {Id} — no raw text available", document.Id);
            return null;
        }

        document.ResetForReprocessing();
        document.MarkExtracting();

        try
        {
            var extraction = await llmService.ExtractAsync(document.RawText, document.DocumentType, ct);
            var validator = validatorFactory.GetValidator(document.DocumentType);
            var validation = validator.Validate(extraction.ExtractedJson);

            document.CompleteExtraction(
                extraction.ExtractedJson, extraction.Confidence,
                extraction.Model, extraction.TokensUsed, validation);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Reprocessing failed for document {Id}", document.Id);
            document.MarkFailed(ex.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);

        JsonElement? extractedData = document.ExtractedJson is not null
            ? JsonSerializer.Deserialize<JsonElement>(document.ExtractedJson)
            : null;

        ValidationResultDto? validationDto = document.Validation is not null
            ? new ValidationResultDto(document.Validation.IsValid, document.Validation.Errors, document.Validation.Warnings)
            : null;

        return new DocumentResponse(
            document.Id, document.FileName, document.DocumentType.ToString(),
            document.Status.ToString(), document.Confidence, extractedData, validationDto,
            document.LlmModel, document.LlmTokensUsed, document.CreatedAt,
            document.ProcessedAt, document.ProcessingAttempts);
    }
}

// ── Delete ───────────────────────────────────────────────────
public sealed record DeleteDocumentCommand(Guid DocumentId) : IRequest<bool>;

public sealed class DeleteDocumentCommandHandler(
    IDocumentRepository repository,
    IUnitOfWork unitOfWork,
    IFileStorageService fileStorage) : IRequestHandler<DeleteDocumentCommand, bool>
{
    public async Task<bool> Handle(DeleteDocumentCommand request, CancellationToken ct)
    {
        var document = await repository.GetByIdAsync(request.DocumentId, ct);
        if (document is null) return false;

        await fileStorage.DeleteAsync(document.StoragePath, ct);
        await repository.DeleteAsync(document, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return true;
    }
}
