using System.Text.Json.Serialization;

namespace DocIntel.Domain.ValueObjects;

// ── Invoice ──────────────────────────────────────────────────
public sealed record InvoiceData(
    string? VendorName,
    string? InvoiceNumber,
    string? Date,
    string? DueDate,
    List<InvoiceLineItem> LineItems,
    decimal? Subtotal,
    decimal? Tax,
    decimal? Total,
    string? Currency);

public sealed record InvoiceLineItem(
    string? Description,
    decimal? Quantity,
    decimal? UnitPrice,
    decimal? Total);

// ── Receipt ──────────────────────────────────────────────────
public sealed record ReceiptData(
    string? MerchantName,
    string? Date,
    string? Time,
    List<ReceiptLineItem> Items,
    decimal? Subtotal,
    decimal? Tax,
    decimal? Total,
    string? PaymentMethod,
    string? Currency);

public sealed record ReceiptLineItem(
    string? Description,
    int? Quantity,
    decimal? Price);

// ── KYC / ID Document ───────────────────────────────────────
public sealed record KycDocumentData(
    string? FullName,
    string? DateOfBirth,
    string? DocumentNumber,
    string? ExpiryDate,
    string? Nationality,
    string? DocumentSubType,
    string? IssuingAuthority,
    string? Address);

// ── Wrapper with confidence ─────────────────────────────────
public sealed record ExtractionResult<T>(
    T Data,
    double Confidence,
    string Model,
    int TokensUsed);
