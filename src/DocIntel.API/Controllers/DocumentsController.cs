using DocIntel.Application.Commands;
using DocIntel.Application.Queries;
using DocIntel.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace DocIntel.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class DocumentsController(ISender mediator) : ControllerBase
{
    /// <summary>Upload and process a PDF document.</summary>
    [HttpPost("process")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [RequestSizeLimit(20 * 1024 * 1024)] // 20 MB
    public async Task<IActionResult> Process(
        IFormFile file,
        [FromForm] string documentType,
        CancellationToken ct)
    {
        if (file.Length == 0)
            return BadRequest("No file uploaded.");

        if (!file.ContentType.Contains("pdf", StringComparison.OrdinalIgnoreCase)
            && !file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            return BadRequest("Only PDF files are supported.");

        if (!Enum.TryParse<DocumentType>(documentType, ignoreCase: true, out var docType))
            return BadRequest($"Invalid document type '{documentType}'. Supported: Invoice, Receipt, KycDocument.");

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        stream.Position = 0;

        var command = new ProcessDocumentCommand(stream, file.FileName, docType);
        var result = await mediator.Send(command, ct);

        return Ok(result);
    }

    /// <summary>Get a processed document by ID.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetDocumentQuery(id), ct);
        return result is not null ? Ok(result) : NotFound();
    }

    /// <summary>List documents with optional filtering.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? type = null,
        CancellationToken ct = default)
    {
        DocumentType? typeFilter = null;
        if (type is not null && Enum.TryParse<DocumentType>(type, ignoreCase: true, out var parsed))
            typeFilter = parsed;

        var result = await mediator.Send(new ListDocumentsQuery(page, pageSize, typeFilter), ct);
        return Ok(result);
    }

    /// <summary>Reprocess a document with the latest extraction logic.</summary>
    [HttpPost("{id:guid}/reprocess")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reprocess(Guid id, CancellationToken ct)
    {
        var doc = await mediator.Send(new GetDocumentQuery(id), ct);
        if (doc is null) return NotFound();

        // The reprocess logic is handled via a dedicated command
        var result = await mediator.Send(new ReprocessDocumentCommand(id), ct);
        return result is not null ? Ok(result) : BadRequest("Reprocessing failed.");
    }

    /// <summary>Delete a document and its extraction data.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new DeleteDocumentCommand(id), ct);
        return result ? NoContent() : NotFound();
    }
}
