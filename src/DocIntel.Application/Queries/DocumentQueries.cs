using System.Text.Json;
using DocIntel.Application.DTOs;
using DocIntel.Application.Interfaces;
using DocIntel.Domain.Entities;
using DocIntel.Domain.Enums;
using MediatR;

namespace DocIntel.Application.Queries;

// ── Get by ID ────────────────────────────────────────────────
public sealed record GetDocumentQuery(Guid Id) : IRequest<DocumentResponse?>;

public sealed class GetDocumentQueryHandler(
    IDocumentRepository repository) : IRequestHandler<GetDocumentQuery, DocumentResponse?>
{
    public async Task<DocumentResponse?> Handle(GetDocumentQuery request, CancellationToken ct)
    {
        var doc = await repository.GetByIdAsync(request.Id, ct);
        if (doc is null) return null;

        return MapToResponse(doc);
    }

    private static DocumentResponse MapToResponse(Document doc)
    {
        JsonElement? extractedData = null;
        if (doc.ExtractedJson is not null)
            extractedData = JsonSerializer.Deserialize<JsonElement>(doc.ExtractedJson);

        ValidationResultDto? validationDto = null;
        if (doc.Validation is not null)
            validationDto = new ValidationResultDto(
                doc.Validation.IsValid, doc.Validation.Errors, doc.Validation.Warnings);

        return new DocumentResponse(
            doc.Id, doc.FileName, doc.DocumentType.ToString(), doc.Status.ToString(),
            doc.Confidence, extractedData, validationDto, doc.LlmModel, doc.LlmTokensUsed,
            doc.CreatedAt, doc.ProcessedAt, doc.ProcessingAttempts);
    }
}

// ── List with pagination ─────────────────────────────────────
public sealed record ListDocumentsQuery(
    int Page = 1,
    int PageSize = 20,
    DocumentType? TypeFilter = null) : IRequest<DocumentListResponse>;

public sealed class ListDocumentsQueryHandler(
    IDocumentRepository repository) : IRequestHandler<ListDocumentsQuery, DocumentListResponse>
{
    public async Task<DocumentListResponse> Handle(ListDocumentsQuery request, CancellationToken ct)
    {
        var (items, totalCount) = await repository.GetPagedAsync(
            request.Page, request.PageSize, request.TypeFilter, ct);

        var summaries = items.Select(d => new DocumentSummary(
            d.Id, d.FileName, d.DocumentType.ToString(), d.Status.ToString(),
            d.Confidence, d.CreatedAt, d.ProcessedAt)).ToList();

        return new DocumentListResponse(summaries, totalCount, request.Page, request.PageSize);
    }
}
