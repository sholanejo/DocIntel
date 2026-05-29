# ADR-002: Post-Extraction Validation Pipeline

**Status:** Accepted  
**Date:** 2026-01-20  
**Decision Makers:** Timothy Nejo

## Context

LLMs can hallucinate or return structurally correct but semantically wrong data (e.g., a negative total, a subtotal that doesn't match line items). We need a validation layer between extraction and storage.

## Decision

Each document type has a dedicated `IExtractionValidator` implementation selected by a factory. Validators perform both structural checks (required fields present, correct types) and semantic checks (totals add up, dates are valid, documents aren't expired).

Validation produces a `ValidationResult` with three states: valid, valid-with-warnings, or invalid-with-errors. This is stored alongside the extraction so consumers can decide their own threshold.

## Consequences

**Positive:**
- Catches LLM hallucinations before they reach downstream systems.
- Cross-field validation (subtotal + tax = total) provides a strong signal of extraction quality.
- Warnings vs errors distinction lets consumers set their own confidence bar.

**Negative:**
- Validators must be maintained per document type.
- Some legitimate documents may fail validation (unusual formatting, non-standard fields).
