using System.Text.Json;
using DocIntel.Application.DTOs;
using DocIntel.Application.Interfaces;
using DocIntel.Application.Validators;
using DocIntel.Domain.Entities;
using DocIntel.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace DocIntel.Application.Commands;

// ── Command ──────────────────────────────────────────────────
public sealed record ProcessDocumentCommand(
    Stream FileStream,
    string FileName,
    DocumentType DocumentType) : IRequest<DocumentResponse>;

// ── Handler — orchestrates the full pipeline ─────────────────
public sealed class ProcessDocumentCommandHandler(
    IDocumentRepository repository,
    IUnitOfWork unitOfWork,
    IPdfTextExtractor pdfExtractor,
    ILlmExtractionService llmService,
    IFileStorageService fileStorage,
    ExtractionValidatorFactory validatorFactory,
    ILogger<ProcessDocumentCommandHandler> logger) : IRequestHandler<ProcessDocumentCommand, DocumentResponse>
{
    public async Task<DocumentResponse> Handle(ProcessDocumentCommand request, CancellationToken ct)
    {
        // 1. Store the uploaded file
        var storagePath = await fileStorage.SaveAsync(request.FileStream, request.FileName, ct);

        var document = Document.Create(request.FileName, storagePath, request.DocumentType);
        await repository.AddAsync(document, ct);
        await unitOfWork.SaveChangesAsync(ct);

        try
        {
            // 2. Extract raw text from PDF
            document.MarkExtracting();
            logger.LogInformation("Extracting text from {FileName}", request.FileName);

            request.FileStream.Position = 0;
            var rawText = await pdfExtractor.ExtractTextAsync(request.FileStream, ct);

            if (string.IsNullOrWhiteSpace(rawText))
            {
                document.MarkFailed("Could not extract any text from the PDF. The file may be image-only or corrupted.");
                await unitOfWork.SaveChangesAsync(ct);
                return MapToResponse(document);
            }

            document.SetRawText(rawText);
            logger.LogInformation("Extracted {Length} characters from {FileName}", rawText.Length, request.FileName);

            // 3. Send to LLM for structured extraction
            logger.LogInformation("Sending to LLM for {DocumentType} extraction", request.DocumentType);
            var extraction = await llmService.ExtractAsync(rawText, request.DocumentType, ct);

            // 4. Validate extracted data
            var validator = validatorFactory.GetValidator(request.DocumentType);
            var validation = validator.Validate(extraction.ExtractedJson);

            // 5. Complete
            document.CompleteExtraction(
                extraction.ExtractedJson,
                extraction.Confidence,
                extraction.Model,
                extraction.TokensUsed,
                validation);

            logger.LogInformation(
                "Document {Id} processed — confidence {Confidence:P0}, valid: {IsValid}",
                document.Id, extraction.Confidence, validation.IsValid);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to process document {Id}", document.Id);
            document.MarkFailed(ex.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return MapToResponse(document);
    }

    private static DocumentResponse MapToResponse(Document doc)
    {
        JsonElement? extractedData = null;
        if (doc.ExtractedJson is not null)
        {
            extractedData = JsonSerializer.Deserialize<JsonElement>(doc.ExtractedJson);
        }

        ValidationResultDto? validationDto = null;
        if (doc.Validation is not null)
        {
            validationDto = new ValidationResultDto(
                doc.Validation.IsValid, doc.Validation.Errors, doc.Validation.Warnings);
        }

        return new DocumentResponse(
            doc.Id,
            doc.FileName,
            doc.DocumentType.ToString(),
            doc.Status.ToString(),
            doc.Confidence,
            extractedData,
            validationDto,
            doc.LlmModel,
            doc.LlmTokensUsed,
            doc.CreatedAt,
            doc.ProcessedAt,
            doc.ProcessingAttempts);
    }
}
