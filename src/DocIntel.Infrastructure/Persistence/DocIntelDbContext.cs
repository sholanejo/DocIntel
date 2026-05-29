using DocIntel.Application.Interfaces;
using DocIntel.Domain.Entities;
using DocIntel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace DocIntel.Infrastructure.Persistence;

public sealed class DocIntelDbContext(
    DbContextOptions<DocIntelDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<Document> Documents => Set<Document>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Document>(b =>
        {
            b.HasKey(d => d.Id);

            b.Property(d => d.FileName).HasMaxLength(500).IsRequired();
            b.Property(d => d.StoragePath).HasMaxLength(1000).IsRequired();
            b.Property(d => d.DocumentType).HasConversion<string>().HasMaxLength(50);
            b.Property(d => d.Status).HasConversion<string>().HasMaxLength(50);
            b.Property(d => d.RawText).HasColumnType("text");
            b.Property(d => d.ExtractedJson).HasColumnType("jsonb");
            b.Property(d => d.LlmModel).HasMaxLength(100);
            b.Property(d => d.FailureReason).HasMaxLength(2000);

            // Store ValidationResult as a JSON column
            b.OwnsOne(d => d.Validation, v =>
            {
                v.ToJson("validation");
            });

            b.HasIndex(d => d.DocumentType);
            b.HasIndex(d => d.Status);
            b.HasIndex(d => d.CreatedAt);
        });
    }

    public override async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        return await base.SaveChangesAsync(ct);
    }
}
