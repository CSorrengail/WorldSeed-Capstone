# Local Ollama End-to-End Test

This repeatable developer test runs one deliberately small, source-traceable rule through the actual local workflow. It does not download or modify models, save a design session, write a game schema, or change canonical game data.

## What it verifies

1. WorldSeed contacts the local Ollama `api/chat` endpoint using a chosen installed model.
2. A `DesignSession` preserves the original source note and gives it the stable ID `source-note-001`.
3. The rule-drafting prompt requests exactly one valid JSON action.
4. WorldSeed parses the response and validates its shape.
5. Every returned rule citation is restricted to the original source note.

Run it from the repository root after starting Ollama:

```powershell
dotnet run --project tools/WorldSeed.EndToEnd -- gemma3:12b
```

The tool prints both the raw response and the accepted structured result. If the model returns malformed JSON or an invalid source citation, or exceeds its three-minute local response window, the tool exits with an error and prints the available diagnostics. This is expected useful feedback about prompt/model compatibility; it never silently accepts malformed output.

The default local profile disables optional model-thinking output and the drafting service requests at most 1,200 generated tokens. These guardrails keep the first interactive workflow from spending several minutes producing internal reasoning or an unnecessarily long JSON artifact.

The draft prompt includes an explicit minimal JSON example. This is intentional: small local models may understand the rule-design request but still omit a required wrapper field without a concrete format example. WorldSeed continues to reject rather than repair an invalid response, preserving a clear boundary between model proposal and validated artifact.

`gemma3:12b` is the current recommended local test model. It fits the available GPU and passed the initial controlled benchmark and reliability suite. Smaller models remain useful for failure-path testing; the installed 35B model is too slow on the current hardware for interactive work.

Machine-specific run results are kept locally in the ignored
`local-ollama-end-to-end-results.md`; they are not required to run these checks.

## Reliability suite

Run the three controlled scenarios with:

```powershell
dotnet run --project tools/WorldSeed.EndToEnd -- gemma3:12b --suite
```

The suite checks a complete procedural rule, an intentionally ambiguous rule that should return one clarification question, and a facilitator-driven rule that should remain a natural-language proposal. It remains isolated from real designer files and canonical game information.
