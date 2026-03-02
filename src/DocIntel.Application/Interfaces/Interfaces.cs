using DocIntel.Domain.Entities;
using DocIntel.Domain.Enums;

namespace DocIntel.Application.Interfaces;

// ── LLM Client ──────────────────────────────────────────────
public interface ILlmExtractionService
{
    Task<LlmExtractionResult> ExtractAsync(
        string documentText, DocumentType documentType, CancellationToken ct = default);
}

public sealed record LlmExtractionResult(
    string ExtractedJson,
    double Confidence,
    string Model,
    int TokensUsed);

// ── PDF Text Extraction ─────────────────────────────────────
public interface IPdfTextExtractor
{
    Task<string> ExtractTextAsync(Stream pdfStream, CancellationToken ct = default);
}

// ── File Storage ────────────────────────────────────────────
public interface IFileStorageService
{
    Task<string> SaveAsync(Stream fileStream, string fileName, CancellationToken ct = default);
    Task<Stream> LoadAsync(string storagePath, CancellationToken ct = default);
    Task DeleteAsync(string storagePath, CancellationToken ct = default);
}

// ── Repository ──────────────────────────────────────────────
public interface IDocumentRepository
{
    Task<Document?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Document document, CancellationToken ct = default);
    Task UpdateAsync(Document document, CancellationToken ct = default);
    Task DeleteAsync(Document document, CancellationToken ct = default);
    Task<(List<Document> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, DocumentType? typeFilter = null, CancellationToken ct = default);
}

// ── Unit of Work ────────────────────────────────────────────
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
