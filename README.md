# 🔍 DocIntel — AI-Powered Document Processing API

A production-ready .NET 8 API that extracts structured data from PDFs (invoices, receipts, KYC documents) using LLM-powered analysis. Upload a document, get back validated, structured JSON.

![.NET 8](https://img.shields.io/badge/.NET-8.0-purple)
![License](https://img.shields.io/badge/license-MIT-green)
![Build](https://img.shields.io/github/actions/workflow/status/sholanejo/docintel/ci.yml?branch=main)

---

## Why This Exists

Every fintech, insurance company, and lending platform needs to extract data from documents — invoices, ID cards, bank statements, receipts. The traditional approach (regex, templates, OCR rules) breaks on every new format. LLMs solve this by understanding document structure semantically.

This project demonstrates how to build a **production-grade** document processing pipeline with LLM integration — not a toy demo, but a system with validation, retry logic, confidence scoring, and an audit trail.

## Architecture

```
┌──────────────┐     ┌───────────────────────────────────────────────────┐
│   Client     │     │                  DocIntel API                     │
│  (Upload PDF)│────▶│                                                   │
└──────────────┘     │  ┌────────────┐  ┌─────────────┐  ┌───────────┐ │
                     │  │ PDF Text   │─▶│ LLM Analysis│─▶│ Validation│ │
                     │  │ Extraction │  │ (Claude /   │  │ Pipeline  │ │
                     │  │ (PdfPig)   │  │  OpenAI)    │  │           │ │
                     │  └────────────┘  └─────────────┘  └─────┬─────┘ │
                     │                                         │       │
                     │  ┌──────────────────────────────────────▼─────┐ │
                     │  │            PostgreSQL                      │ │
                     │  │  Documents │ Extractions │ Audit Trail     │ │
                     │  └────────────────────────────────────────────┘ │
                     └───────────────────────────────────────────────────┘
```

## Supported Document Types

| Type | Extracted Fields |
|---|---|
| **Invoice** | Vendor name, invoice number, date, line items, subtotal, tax, total, currency, due date |
| **Receipt** | Merchant, date, items, total, payment method, tax |
| **KYC / ID Document** | Full name, date of birth, document number, expiry date, nationality, document type |

## Quick Start

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- An API key from [Anthropic (Claude)](https://console.anthropic.com/) or [OpenAI](https://platform.openai.com/)

### Configure API Key

```bash
# Option 1: Environment variable
export LLM__ApiKey="sk-ant-your-key-here"
export LLM__Provider="Anthropic"  # or "OpenAI"

# Option 2: User secrets (development)
cd src/DocIntel.API
dotnet user-secrets set "LLM:ApiKey" "sk-ant-your-key-here"
dotnet user-secrets set "LLM:Provider" "Anthropic"
```

### Run with Docker

```bash
docker compose up -d
# API available at http://localhost:5050
# Swagger UI at http://localhost:5050/swagger
```

### Run Locally

```bash
# Start PostgreSQL
docker compose up -d postgres

# Run the API
cd src/DocIntel.API
dotnet run
```

## Usage

### Upload and Process a Document

```bash
curl -X POST http://localhost:5050/api/documents/process \
  -F "file=@invoice.pdf" \
  -F "documentType=Invoice"
```

**Response:**
```json
{
  "documentId": "a1b2c3d4-...",
  "documentType": "Invoice",
  "status": "Completed",
  "confidence": 0.94,
  "extractedData": {
    "vendorName": "Acme Corp",
    "invoiceNumber": "INV-2026-0042",
    "date": "2026-05-15",
    "lineItems": [
      { "description": "Widget Pro", "quantity": 10, "unitPrice": 25.00, "total": 250.00 }
    ],
    "subtotal": 250.00,
    "tax": 20.00,
    "total": 270.00,
    "currency": "USD"
  },
  "validationResults": {
    "isValid": true,
    "errors": [],
    "warnings": ["Tax rate (8%) differs from standard rate"]
  }
}
```

### Get Document by ID

```bash
curl http://localhost:5050/api/documents/a1b2c3d4-...
```

### List Processed Documents

```bash
curl "http://localhost:5050/api/documents?page=1&pageSize=20&type=Invoice"
```

### Reprocess a Document

```bash
curl -X POST http://localhost:5050/api/documents/a1b2c3d4-.../reprocess
```

## API Endpoints

| Method | Endpoint | Description |
|---|---|---|
| `POST` | `/api/documents/process` | Upload and process a PDF |
| `GET` | `/api/documents/{id}` | Get document with extraction results |
| `GET` | `/api/documents` | List documents (filterable, paginated) |
| `POST` | `/api/documents/{id}/reprocess` | Re-extract with latest LLM prompt |
| `DELETE` | `/api/documents/{id}` | Delete document and extraction data |
| `GET` | `/health` | Health check |

## Project Structure

```
src/
├── DocIntel.API              → Controllers, middleware, file upload handling
├── DocIntel.Application      → Commands, queries, validation, DTOs
├── DocIntel.Domain           → Entities, enums, value objects, business rules
└── DocIntel.Infrastructure   → EF Core, LLM clients, PDF extraction, file storage
tests/
└── DocIntel.UnitTests        → Domain logic and extraction validation tests
docs/
└── adr/                      → Architecture Decision Records
```

## Extending with New Document Types

1. Add the type to `DocumentType` enum
2. Create an extraction schema in `DocIntel.Domain/ValueObjects/`
3. Add a prompt template in `DocIntel.Infrastructure/LlmClient/Prompts/`
4. Add validation rules in `DocIntel.Application/Validators/`

## LLM Provider Configuration

DocIntel supports both Anthropic (Claude) and OpenAI. Switch by changing `LLM:Provider` in config.

| Setting | Description | Default |
|---|---|---|
| `LLM:Provider` | `Anthropic` or `OpenAI` | `Anthropic` |
| `LLM:ApiKey` | Your API key | — |
| `LLM:Model` | Model name | `claude-sonnet-4-20250514` |
| `LLM:MaxRetries` | Retry count on failure | `3` |

## License

MIT — use commercially, modify freely.

---

Built by [Timothy Nejo](https://linkedin.com/in/shola-nejo) — Senior Software Engineer building intelligent fintech systems.
