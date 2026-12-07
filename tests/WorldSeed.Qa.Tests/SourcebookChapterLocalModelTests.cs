using System.Text.Json;
using System.Text.RegularExpressions;
using WorldSeed.LlmIntegration;
using WorldSeed.Publication;

namespace WorldSeed.Qa.Tests;

public class SourcebookChapterLocalModelTests
{
    [Fact]
    public async Task Supplied_export_slice_is_organized_then_written_as_one_reviewable_chapter()
    {
        var modelName = Environment.GetEnvironmentVariable("WORLDSEED_SOURCEBOOK_CHAPTER_MODEL");
        var path = Environment.GetEnvironmentVariable("WORLDSEED_SOURCEBOOK_CHAPTER_INPUT");
        if (string.IsNullOrWhiteSpace(modelName) || string.IsNullOrWhiteSpace(path)) Assert.Skip("Opt In With Local Model And Supplied Export Path; No Downloads Or Implicit Owner Data Access.");
        var token = TestContext.Current.CancellationToken;
        var text = await File.ReadAllTextAsync(path!, token);
        var titles = new[] { "Ability Score Generation", "Ability Scores Definition", "Ability Score Ceiling", "Ancestry Score Increases",
            "Branch Trait Application", "Character Elements", "Alignment Roleplaying Tendency", "Feature Retention" };
        var units = titles.Select((title, i) =>
        {
            var match = Regex.Match(text, @"(?ms)^### " + Regex.Escape(title) + @"\r?\n\s*\r?\n(.*?)(?=^### |^## |^<a |\z)");
            Assert.True(match.Success, "Missing Export Heading: " + title);
            return new PublicationUnit("qa-source:" + i, PublicationUnitKind.Rule, title, null, [], match.Groups[1].Value.Trim());
        }).ToArray();
        var snapshot = new PublicationSnapshot("qa-snapshot", "qa-project", "QA Character Creation", "rules", 1, "schema", 1, "data", "hash", [], DateTimeOffset.UtcNow, "", "{}", units);
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        var maximum = int.TryParse(Environment.GetEnvironmentVariable("WORLDSEED_SOURCEBOOK_CHAPTER_CAP"), out var cap) ? Math.Clamp(cap, 1, 6) : 6;
        var client = new Capped(new OllamaChatClient(http, OllamaDefaults.CreateProfile("qa", "QA", modelName!) with { ContextWindowTokens = 16384 }), maximum);
        var chapters = await new PublicationPlacementService(client).OrganizeAsync(snapshot, "Character Creation", cancellationToken: token);
        var targets = PublicationSourcebookService.Targets(snapshot, chapters);
        var directory = Environment.GetEnvironmentVariable("WORLDSEED_SOURCEBOOK_CHAPTER_EVIDENCE");
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
        if (!string.IsNullOrWhiteSpace(directory)) await File.WriteAllTextAsync(Path.Combine(directory, "placement-evidence.json"), JsonSerializer.Serialize(new { modelName, calls = client.Calls, units, chapters, targets, raw = client.Raw }, new JsonSerializerOptions { WriteIndented = true }), token);
        Assert.DoesNotContain(chapters, chapter => chapter.PlacementPending);
        Assert.InRange(targets.Count, 1, 4); // A subsection per statement would repeat the reported defect.
        var proposals = new List<PublicationEditorialProposal>();
        foreach (var target in targets)
            proposals.Add((await new PublicationEditorialGenerationService(client).GenerateAsync(new(snapshot, target.Id, SourcebookTarget: target), token)).Proposal);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "chapter-evidence.json"), JsonSerializer.Serialize(new { modelName, calls = client.Calls, units, chapters, targets, proposals, raw = client.Raw }, new JsonSerializerOptions { WriteIndented = true }), token);
            await File.WriteAllTextAsync(Path.Combine(directory, "chapter-preview-unapproved.md"), "# Character Creation — Unapproved QA Preview\n\n" + string.Join("\n\n", proposals.Select(proposal => proposal.ProposedMarkdown)), token);
        }
        Assert.All(proposals, proposal => Assert.DoesNotContain("qa-source:", proposal.ProposedMarkdown));
        Assert.InRange(client.Calls, 2, 6);
    }

    private sealed class Capped(ILanguageModelClient inner, int maximum) : ILanguageModelClient
    {
        public int Calls;
        public List<string> Raw = [];
        public async Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken token = default)
        {
            if (Calls >= maximum) throw new InvalidOperationException("Chapter Smoke Request Cap Reached.");
            Calls++; var result = await inner.CompleteAsync(request, token); Raw.Add(result.Content); return result;
        }
    }
}
