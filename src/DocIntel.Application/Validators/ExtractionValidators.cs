using System.Text.Json;
using DocIntel.Domain.Enums;
using DocIntel.Domain.ValueObjects;

namespace DocIntel.Application.Validators;

// ── Interface ────────────────────────────────────────────────
public interface IExtractionValidator
{
    ValidationResult Validate(string extractedJson);
}

// ── Factory ──────────────────────────────────────────────────
public sealed class ExtractionValidatorFactory
{
    public IExtractionValidator GetValidator(DocumentType type) => type switch
    {
        DocumentType.Invoice => new InvoiceValidator(),
        DocumentType.Receipt => new ReceiptValidator(),
        DocumentType.KycDocument => new KycDocumentValidator(),
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}

// ── Invoice Validator ────────────────────────────────────────
public sealed class InvoiceValidator : IExtractionValidator
{
    public ValidationResult Validate(string extractedJson)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        try
        {
            using var doc = JsonDocument.Parse(extractedJson);
            var root = doc.RootElement;

            // Required fields
            if (!ValidatorHelpers.HasNonEmptyString(root, "vendorName"))
                errors.Add("Missing required field: vendorName");
            if (!ValidatorHelpers.HasNonEmptyString(root, "invoiceNumber"))
                errors.Add("Missing required field: invoiceNumber");
            if (!ValidatorHelpers.HasNonEmptyString(root, "date"))
                errors.Add("Missing required field: date");

            // Numeric validation
            var subtotal = ValidatorHelpers.GetDecimal(root, "subtotal");
            var tax = ValidatorHelpers.GetDecimal(root, "tax");
            var total = ValidatorHelpers.GetDecimal(root, "total");

            if (total.HasValue && total.Value <= 0)
                errors.Add("Total must be greater than zero");

            // Cross-field validation: subtotal + tax ≈ total
            if (subtotal.HasValue && tax.HasValue && total.HasValue)
            {
                var expected = subtotal.Value + tax.Value;
                var diff = Math.Abs(expected - total.Value);
                if (diff > 0.02m)
                    warnings.Add($"Subtotal ({subtotal:F2}) + Tax ({tax:F2}) = {expected:F2}, but Total is {total:F2}");
            }

            // Line items
            if (root.TryGetProperty("lineItems", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                if (items.GetArrayLength() == 0)
                    warnings.Add("Invoice has no line items");

                var lineTotal = 0m;
                foreach (var item in items.EnumerateArray())
                {
                    var itemTotal = ValidatorHelpers.GetDecimal(item, "total");
                    if (itemTotal.HasValue) lineTotal += itemTotal.Value;
                }

                if (subtotal.HasValue && lineTotal > 0 && Math.Abs(lineTotal - subtotal.Value) > 0.02m)
                    warnings.Add($"Sum of line items ({lineTotal:F2}) doesn't match subtotal ({subtotal:F2})");
            }

            // Date validation
            if (ValidatorHelpers.HasNonEmptyString(root, "date") && !ValidatorHelpers.IsValidDate(root.GetProperty("date").GetString()!))
                warnings.Add("Date format may be incorrect");

            if (ValidatorHelpers.HasNonEmptyString(root, "dueDate") && !ValidatorHelpers.IsValidDate(root.GetProperty("dueDate").GetString()!))
                warnings.Add("Due date format may be incorrect");
        }
        catch (JsonException)
        {
            errors.Add("Extracted data is not valid JSON");
        }

        return new ValidationResult(errors.Count == 0, errors, warnings);
    }
}

// ── Receipt Validator ────────────────────────────────────────
public sealed class ReceiptValidator : IExtractionValidator
{
    public ValidationResult Validate(string extractedJson)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        try
        {
            using var doc = JsonDocument.Parse(extractedJson);
            var root = doc.RootElement;

            if (!ValidatorHelpers.HasNonEmptyString(root, "merchantName"))
                errors.Add("Missing required field: merchantName");

            var total = ValidatorHelpers.GetDecimal(root, "total");
            if (!total.HasValue || total.Value <= 0)
                errors.Add("Total is missing or invalid");

            if (!ValidatorHelpers.HasNonEmptyString(root, "date"))
                warnings.Add("Missing date field");
        }
        catch (JsonException)
        {
            errors.Add("Extracted data is not valid JSON");
        }

        return new ValidationResult(errors.Count == 0, errors, warnings);
    }
}

// ── KYC Document Validator ──────────────────────────────────
public sealed class KycDocumentValidator : IExtractionValidator
{
    public ValidationResult Validate(string extractedJson)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        try
        {
            using var doc = JsonDocument.Parse(extractedJson);
            var root = doc.RootElement;

            if (!ValidatorHelpers.HasNonEmptyString(root, "fullName"))
                errors.Add("Missing required field: fullName");
            if (!ValidatorHelpers.HasNonEmptyString(root, "documentNumber"))
                errors.Add("Missing required field: documentNumber");

            if (!ValidatorHelpers.HasNonEmptyString(root, "dateOfBirth"))
                warnings.Add("Missing date of birth");

            // Check expiry
            if (ValidatorHelpers.HasNonEmptyString(root, "expiryDate"))
            {
                var expiryStr = root.GetProperty("expiryDate").GetString()!;
                if (DateTime.TryParse(expiryStr, out var expiry) && expiry < DateTime.UtcNow)
                    warnings.Add("Document appears to be expired");
            }
            else
            {
                warnings.Add("Missing expiry date");
            }
        }
        catch (JsonException)
        {
            errors.Add("Extracted data is not valid JSON");
        }

        return new ValidationResult(errors.Count == 0, errors, warnings);
    }
}

// ── Shared helpers ──────────────────────────────────────────
file static class ValidatorHelpers
{
    public static bool HasNonEmptyString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var prop)
               && prop.ValueKind == JsonValueKind.String
               && !string.IsNullOrWhiteSpace(prop.GetString());
    }

    public static decimal? GetDecimal(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var prop)) return null;
        return prop.ValueKind == JsonValueKind.Number ? prop.GetDecimal() : null;
    }

    public static bool IsValidDate(string dateStr)
    {
        return DateTime.TryParse(dateStr, out _);
    }
}
