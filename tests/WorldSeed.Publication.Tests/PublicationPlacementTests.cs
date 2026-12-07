using System.Text.Json;
using System.Text.Json.Nodes;
using WorldSeed.LlmIntegration;
using WorldSeed.Publication;

namespace WorldSeed.Publication.Tests;

public class PublicationPlacementTests
{
    [Fact]
    public async Task Semantic_placement_checkpoints_and_resumes_only_unfinished_bodies()
    {
        var snapshot = PublicationSourcebookTests.Snapshot(40);
        var client = new PlacementModel(); var stop = false;
        IReadOnlyList<PublicationBookChapter>? saved = null;
        await new PublicationPlacementService(client).OrganizeAsync(snapshot, "Playing Together | unrelated", checkpoint: chapters =>
        {
            saved = chapters; if (chapters.Any(chapter => chapter.SourceUnitIds.Count > 0 && !chapter.PlacementPending)) stop = true;
            return Task.CompletedTask;
        }, stop: () => stop);
        Assert.Equal(1, client.Calls);
        Assert.NotNull(saved);
        Assert.Equal(24, saved!.Single(chapter => chapter.PlacementPending).SourceUnitIds.Count);
        PublicationSourcebookService.Validate(snapshot, saved);
        var initial = PublicationEditionService.CreateInitial(snapshot, DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => PublicationEditionService.CreateRevision(snapshot,
            new("Book", null, initial.SectionOrder, initial.IncludedSectionIds, initial.EntitySectionOrder, true, SourcebookChapters: saved), null, DateTimeOffset.UtcNow));
        var resumed = await new PublicationPlacementService(client).OrganizeAsync(snapshot, "Playing Together | unrelated", saved);
        Assert.Equal(3, client.Calls);
        Assert.DoesNotContain(resumed, chapter => chapter.PlacementPending);
        Assert.Equal(40, resumed.Sum(chapter => chapter.SourceUnitIds.Count));
        Assert.Single(resumed[0].Sections!);
    }

    [Fact]
    public async Task Invalid_assignments_preserve_siblings_and_retry_only_missing_ids()
    {
        var snapshot = PublicationSourcebookTests.Snapshot(3);
        var client = new PlacementModel { FirstPartial = true };
        var result = await new PublicationPlacementService(client).OrganizeAsync(snapshot, "Community");
        Assert.Equal(2, client.Calls);
        Assert.Equal(new[] { 3, 2 }, client.Sizes);
        Assert.Equal(3, Assert.Single(result).SourceUnitIds.Count);
        Assert.Contains("Check subject", result[0].ReviewNotes!.Values);
    }

    [Fact]
    public void Duplicate_reader_text_keeps_origin_ids_and_only_proven_technical_units_are_excluded()
    {
        var snapshot = PublicationSourcebookTests.Snapshot(1);
        var original = snapshot.Units![0];
        snapshot = snapshot with { Units = [original, original with { Id = "other-origin" },
            new("tech", PublicationUnitKind.ValueType, "Unrelated Migration List", null, [], "Technical list", IsTechnicalMetadata: true),
            new("real", PublicationUnitKind.ValueType, "Variant", null, [], "A legitimate game category.")] };
        var chapters = PublicationSourcebookService.Assign(snapshot, "Rules | community");
        Assert.Equal(3, chapters.Sum(chapter => chapter.SourceUnitIds.Count));
        var rendered = PublicationSourcebookService.Render(snapshot, "Book", null, chapters, new Dictionary<string, PublicationEditorialProposal>());
        Assert.Equal(1, rendered.Split(original.MarkdownBody).Length - 1);
        Assert.Contains("legitimate game category", rendered);
        Assert.DoesNotContain("Technical list", rendered);
        Assert.Equal(2, PublicationSourcebookService.Targets(snapshot, chapters).SelectMany(target => target.SourceUnitIds).Count(id => id is "rule:1" or "other-origin"));
    }

    private sealed class PlacementModel : ILanguageModelClient
    {
        public int Calls; public bool FirstPartial; public List<int> Sizes = [];
        public Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken token = default)
        {
            Calls++; var input = JsonNode.Parse(request.Messages[1].Content)!; var ids = input["units"]!.AsArray().Select(unit => unit!["id"]!.GetValue<string>()).ToArray();
            Sizes.Add(ids.Length);
            var values = new JsonObject();
            foreach (var id in FirstPartial && Calls == 1 ? ids.Take(1) : ids)
                values[id] = JsonSerializer.SerializeToNode(new { chapter = "c01", section = "Shared Procedure", reviewNote = "Check subject" });
            return Task.FromResult(new LlmChatResponse(new JsonObject { ["assignments"] = values }.ToJsonString(), "fake", null));
        }
    }
}
