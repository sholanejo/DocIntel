# ADR-001: LLM Provider Abstraction

**Status:** Accepted  
**Date:** 2026-01-20  
**Decision Makers:** Timothy Nejo

## Context

Document extraction depends on an LLM for structured data output. We need to support at least Anthropic (Claude) and OpenAI, and potentially switch providers without changing business logic.

## Decision

We define `ILlmExtractionService` in the Application layer. Each provider gets its own Infrastructure implementation (`ClaudeLlmExtractionService`, `OpenAiLlmExtractionService`). Provider selection happens at startup via configuration.

The LLM client is responsible for prompt construction, API communication, retry logic, response parsing, and confidence estimation. The Application layer never touches HTTP or provider-specific details.

## Consequences

**Positive:**
- Switching providers requires zero code changes — just update `LLM:Provider` in config.
- Each provider implementation can optimize for its API's strengths (e.g., Claude's system prompts, OpenAI's JSON mode).
- Unit tests mock the interface without any HTTP concerns.

**Negative:**
- Prompt templates may need per-provider tuning for optimal results.
- Confidence estimation is a heuristic, not a provider-native feature.
