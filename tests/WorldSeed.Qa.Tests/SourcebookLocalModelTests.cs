using System.Text.Json;
using WorldSeed.LlmIntegration;
using WorldSeed.Publication;

namespace WorldSeed.Qa.Tests;

public class SourcebookLocalModelTests
{
    [Fact]
    public async Task Local_outline_and_connected_section_are_saved_as_reviewable_proposals()
    {
        var name = Environment.GetEnvironmentVariable("WORLDSEED_SOURCEBOOK_LIVE_MODEL");
        if (string.IsNullOrWhiteSpace(name)) Assert.Skip("Opt In With WORLDSEED_SOURCEBOOK_LIVE_MODEL. No Downloads Or Implicit Model Calls.");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        var client = new Capped(new OllamaChatClient(http, OllamaDefaults.CreateProfile("qa", "QA", name!) with { ContextWindowTokens = 16384 }));
        var snapshot = new PublicationSnapshot("snapshot", "project", "Community Journeys", "rules", 1, "schema", 1, "data", "hash", [], DateTimeOffset.UtcNow, "", "{}",
        [new("rule:1", PublicationUnitKind.Rule, "Journey Supplies", null, [], "A journey costs two supplies. If the group rests, it spends no supplies."),
         new("rule:2", PublicationUnitKind.Rule, "Journey Rest", null, [], "Rest requires one uninterrupted hour. Interrupted rest gives no benefit."),
         new("rule:3", PublicationUnitKind.Rule, "Community Bonds", null, [], "A community gains one bond after an agreement. A broken agreement removes that bond.")]);
        var outline = await PublicationSourcebookService.ProposeOutlineAsync(snapshot, client, TestContext.Current.CancellationToken);
        var chapters = PublicationSourcebookService.Assign(snapshot, outline);
        var target = PublicationSourcebookService.Targets(snapshot, chapters)[0];
        var result = await new PublicationEditorialGenerationService(client).GenerateAsync(new(snapshot, target.Id, SourcebookTarget: target), TestContext.Current.CancellationToken);
        var evidence = Environment.GetEnvironmentVariable("WORLDSEED_SOURCEBOOK_LIVE_EVIDENCE");
        if (!string.IsNullOrWhiteSpace(evidence))
        {
            Directory.CreateDirectory(evidence);
            await File.WriteAllTextAsync(Path.Combine(evidence, "sourcebook-sample.json"), JsonSerializer.Serialize(new { model = name, calls = client.Calls, outline, target,
                sources = snapshot.Units!.Where(unit => target.SourceUnitIds.Contains(unit.Id)), proposal = result.Proposal, raw = result.RawModelOutput }, new JsonSerializerOptions { WriteIndented = true }));
        }
        Assert.Equal(2, client.Calls);
        Assert.False(string.IsNullOrWhiteSpace(result.Proposal.ProposedMarkdown));
        Assert.DoesNotContain("rule:", result.Proposal.ProposedMarkdown);
        PublicationEditorialProposalService.Validate(snapshot, result.Proposal);
    }

    private sealed class Capped(ILanguageModelClient inner) : ILanguageModelClient
    {
        public int Calls;
        public Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken cancellationToken = default)
        {
            if (Calls >= 2) throw new InvalidOperationException("Sourcebook Smoke Cap Reached.");
            Calls++; return inner.CompleteAsync(request, cancellationToken);
        }
    }
}
