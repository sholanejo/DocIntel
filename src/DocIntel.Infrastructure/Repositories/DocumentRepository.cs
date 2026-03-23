using DocIntel.Application.Interfaces;
using DocIntel.Domain.Entities;
using DocIntel.Domain.Enums;
using DocIntel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DocIntel.Infrastructure.Repositories;

public sealed class DocumentRepository(DocIntelDbContext context) : IDocumentRepository
{
    public async Task<Document?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await context.Documents.FindAsync([id], ct);
    }

    public async Task AddAsync(Document document, CancellationToken ct = default)
    {
        await context.Documents.AddAsync(document, ct);
    }

    public Task UpdateAsync(Document document, CancellationToken ct = default)
    {
        context.Documents.Update(document);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Document document, CancellationToken ct = default)
    {
        context.Documents.Remove(document);
        return Task.CompletedTask;
    }

    public async Task<(List<Document> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, DocumentType? typeFilter = null, CancellationToken ct = default)
    {
        var query = context.Documents.AsNoTracking().AsQueryable();

        if (typeFilter.HasValue)
            query = query.Where(d => d.DocumentType == typeFilter.Value);

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(d => d.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
