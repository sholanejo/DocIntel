using DocIntel.Application.Validators;
using DocIntel.Domain.Entities;
using DocIntel.Domain.Enums;
using DocIntel.Domain.Exceptions;
using Xunit;

namespace DocIntel.UnitTests;

public class DocumentEntityTests
{
    [Fact]
    public void Create_ShouldReturnPendingDocument()
    {
        var doc = Document.Create("invoice.pdf", "/path/invoice.pdf", DocumentType.Invoice);

        Assert.Equal("invoice.pdf", doc.FileName);
        Assert.Equal(ProcessingStatus.Pending, doc.Status);
        Assert.Equal(0, doc.ProcessingAttempts);
    }

    [Fact]
    public void Create_WithEmptyFileName_ShouldThrow()
    {
        Assert.Throws<DocumentDomainException>(() =>
            Document.Create("", "/path", DocumentType.Invoice));
    }

    [Fact]
    public void MarkExtracting_ShouldIncrementAttempts()
    {
        var doc = Document.Create("test.pdf", "/path", DocumentType.Receipt);

        doc.MarkExtracting();

        Assert.Equal(ProcessingStatus.Extracting, doc.Status);
        Assert.Equal(1, doc.ProcessingAttempts);
    }

    [Fact]
    public void CanRetry_ShouldRespectMaxAttempts()
    {
        var doc = Document.Create("test.pdf", "/path", DocumentType.Invoice);

        doc.MarkExtracting();
        doc.MarkExtracting();
        Assert.True(doc.CanRetry(3));

        doc.MarkExtracting();
        Assert.False(doc.CanRetry(3));
    }

    [Fact]
    public void ResetForReprocessing_ShouldClearResults()
    {
        var doc = Document.Create("test.pdf", "/path", DocumentType.Invoice);
        doc.MarkExtracting();
        doc.CompleteExtraction("{}", 0.9, "claude", 100,
            new Domain.ValueObjects.ValidationResult(true, [], []));

        doc.ResetForReprocessing();

        Assert.Equal(ProcessingStatus.Pending, doc.Status);
        Assert.Null(doc.ExtractedJson);
        Assert.Null(doc.Confidence);
        Assert.Null(doc.ProcessedAt);
    }
}

public class InvoiceValidatorTests
{
    private readonly InvoiceValidator _validator = new();

    [Fact]
    public void ValidInvoice_ShouldPass()
    {
        var json = """
        {
            "vendorName": "Acme Corp",
            "invoiceNumber": "INV-001",
            "date": "2026-01-15",
            "dueDate": "2026-02-15",
            "lineItems": [
                { "description": "Widget", "quantity": 10, "unitPrice": 5.00, "total": 50.00 }
            ],
            "subtotal": 50.00,
            "tax": 4.00,
            "total": 54.00,
            "currency": "USD"
        }
        """;

        var result = _validator.Validate(json);
        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void MissingVendorName_ShouldFail()
    {
        var json = """
        {
            "vendorName": null,
            "invoiceNumber": "INV-001",
            "date": "2026-01-15",
            "total": 100.00
        }
        """;

        var result = _validator.Validate(json);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("vendorName"));
    }

    [Fact]
    public void MismatchedTotals_ShouldWarn()
    {
        var json = """
        {
            "vendorName": "Test",
            "invoiceNumber": "INV-001",
            "date": "2026-01-15",
            "subtotal": 100.00,
            "tax": 10.00,
            "total": 120.00,
            "lineItems": [],
            "currency": "USD"
        }
        """;

        var result = _validator.Validate(json);
        Assert.True(result.IsValid);
        Assert.Contains(result.Warnings, w => w.Contains("Subtotal"));
    }

    [Fact]
    public void InvalidJson_ShouldFail()
    {
        var result = _validator.Validate("not json at all");
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("not valid JSON"));
    }
}

public class KycValidatorTests
{
    private readonly KycDocumentValidator _validator = new();

    [Fact]
    public void ValidKycDocument_ShouldPass()
    {
        var json = """
        {
            "fullName": "Timothy Nejo",
            "dateOfBirth": "1995-06-15",
            "documentNumber": "A12345678",
            "expiryDate": "2030-12-31",
            "nationality": "Nigerian",
            "documentSubType": "passport",
            "issuingAuthority": "NIS",
            "address": "Lagos, Nigeria"
        }
        """;

        var result = _validator.Validate(json);
        Assert.True(result.IsValid);
    }

    [Fact]
    public void ExpiredDocument_ShouldWarn()
    {
        var json = """
        {
            "fullName": "John Doe",
            "documentNumber": "X999",
            "expiryDate": "2020-01-01"
        }
        """;

        var result = _validator.Validate(json);
        Assert.True(result.IsValid);
        Assert.Contains(result.Warnings, w => w.Contains("expired"));
    }

    [Fact]
    public void MissingName_ShouldFail()
    {
        var json = """
        {
            "fullName": null,
            "documentNumber": "X999"
        }
        """;

        var result = _validator.Validate(json);
        Assert.False(result.IsValid);
    }
}

public class ReceiptValidatorTests
{
    private readonly ReceiptValidator _validator = new();

    [Fact]
    public void ValidReceipt_ShouldPass()
    {
        var json = """
        {
            "merchantName": "Coffee Shop",
            "date": "2026-05-20",
            "total": 12.50,
            "items": [{ "description": "Latte", "quantity": 1, "price": 12.50 }]
        }
        """;

        var result = _validator.Validate(json);
        Assert.True(result.IsValid);
    }

    [Fact]
    public void ZeroTotal_ShouldFail()
    {
        var json = """
        {
            "merchantName": "Shop",
            "total": 0
        }
        """;

        var result = _validator.Validate(json);
        Assert.False(result.IsValid);
    }
}
