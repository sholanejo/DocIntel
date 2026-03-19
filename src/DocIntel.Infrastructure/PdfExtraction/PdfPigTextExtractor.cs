using System.Text;
using DocIntel.Application.Interfaces;
using Microsoft.Extensions.Logging;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace DocIntel.Infrastructure.PdfExtraction;

public sealed class PdfPigTextExtractor(
    ILogger<PdfPigTextExtractor> logger) : IPdfTextExtractor
{
    public Task<string> ExtractTextAsync(Stream pdfStream, CancellationToken ct = default)
    {
        var sb = new StringBuilder();

        try
        {
            using var document = PdfDocument.Open(pdfStream);

            logger.LogInformation("PDF has {PageCount} pages", document.NumberOfPages);

            foreach (var page in document.GetPages())
            {
                ct.ThrowIfCancellationRequested();

                var text = page.Text;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    sb.AppendLine($"--- Page {page.Number} ---");
                    sb.AppendLine(text);
                    sb.AppendLine();
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to extract text from PDF");
            throw new InvalidOperationException("Could not read the PDF file. It may be corrupted or password-protected.", ex);
        }

        var result = sb.ToString().Trim();

        // Truncate very long documents to stay within LLM context windows
        const int maxChars = 50_000;
        if (result.Length > maxChars)
        {
            logger.LogWarning("Document text truncated from {Original} to {Max} characters",
                result.Length, maxChars);
            result = result[..maxChars] + "\n\n[TRUNCATED — document exceeds maximum length]";
        }

        return Task.FromResult(result);
    }
}
