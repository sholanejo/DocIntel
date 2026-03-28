using DocIntel.API.Middleware;
using DocIntel.Application.Interfaces;
using DocIntel.Application.Validators;
using DocIntel.Infrastructure.LlmClient;
using DocIntel.Infrastructure.Persistence;
using DocIntel.Infrastructure.PdfExtraction;
using DocIntel.Infrastructure.Repositories;
using DocIntel.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ── MediatR ─────────────────────────────────────────────────
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssemblyContaining<DocIntel.Application.Commands.ProcessDocumentCommand>());

// ── Persistence ─────────────────────────────────────────────
builder.Services.AddDbContext<DocIntelDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IDocumentRepository, DocumentRepository>();
builder.Services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<DocIntelDbContext>());

// ── PDF Extraction ──────────────────────────────────────────
builder.Services.AddSingleton<IPdfTextExtractor, PdfPigTextExtractor>();

// ── File Storage ────────────────────────────────────────────
builder.Services.AddSingleton<IFileStorageService, LocalFileStorageService>();

// ── LLM Provider ────────────────────────────────────────────
builder.Services.Configure<LlmSettings>(builder.Configuration.GetSection("LLM"));

var llmProvider = builder.Configuration["LLM:Provider"]?.ToLowerInvariant() ?? "anthropic";

if (llmProvider == "openai")
{
    builder.Services.AddHttpClient<ILlmExtractionService, OpenAiLlmExtractionService>();
}
else
{
    builder.Services.AddHttpClient<ILlmExtractionService, ClaudeLlmExtractionService>();
}

// ── Validators ──────────────────────────────────────────────
builder.Services.AddSingleton<ExtractionValidatorFactory>();

// ── Health Checks ───────────────────────────────────────────
builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString("DefaultConnection")!);

// ── API ─────────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "DocIntel — Document Intelligence API",
        Version = "v1",
        Description = "AI-powered document processing and structured data extraction"
    });
});

var app = builder.Build();

// ── Pipeline ────────────────────────────────────────────────
app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapHealthChecks("/health");

// ── Auto-migrate ────────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<DocIntelDbContext>();
    await db.Database.EnsureCreatedAsync();
}

await app.RunAsync();

public partial class Program { }
