using System.Text.Json;
using WorldSeed.Publication;
using Xunit;

namespace WorldSeed.Publication.Tests;

public class PublicationSourcebookTests
{
    public static PublicationSnapshot Snapshot(int count = 60) => new("snapshot", "project", "My Game", "rules", 1, "schema", 1, "data", "hash", [], DateTimeOffset.UtcNow, "", "{}",
        Enumerable.Range(1, count).Select(i => new PublicationUnit("rule:" + i, PublicationUnitKind.Rule,
            i % 2 == 0 ? "Journey " + i : "Community " + i, null, [new("working-rule", "r" + i)],
            i % 2 == 0 ? "A journey requires two supplies unless the group rests." : "A community gains one bond after an agreement.")).ToArray());

    [Fact]
    public void Outline_assigns_every_source_once_and_chunks_large_chapters()
    {
        var snapshot = Snapshot();
        var chapters = PublicationSourcebookService.Assign(snapshot, "Journeys | journey\nCommunities | community");
        Assert.Equal(2, chapters.Count);
        Assert.All(chapters, chapter => Assert.Equal(30, chapter.SourceUnitIds.Count));
        var targets = PublicationSourcebookService.Targets(snapshot, chapters);
        Assert.Equal(4, targets.Count);
        Assert.All(targets, target => Assert.InRange(target.SourceUnitIds.Count, 1, 24));
        Assert.Equal(60, targets.SelectMany(target => target.SourceUnitIds).Distinct().Count());
        Assert.Equal(targets.Select(target => target.Id), PublicationSourcebookService.Targets(snapshot, chapters).Select(target => target.Id));
    }

    [Fact]
    public void Unmatched_sources_remain_visible_and_duplicate_or_missing_coverage_is_rejected()
    {
        var snapshot = Snapshot(4);
        var chapters = PublicationSourcebookService.Assign(snapshot, "Journeys | journey");
        Assert.Contains(chapters, chapter => chapter.Title == "Additional Material");
        Assert.Throws<ArgumentException>(() => PublicationSourcebookService.Validate(snapshot, chapters.Take(1).ToArray()));
        Assert.Throws<ArgumentException>(() => PublicationSourcebookService.Validate(snapshot, chapters.Concat(chapters).ToArray()));
    }

    [Fact]
    public void Custom_editorial_target_is_bound_to_title_snapshot_and_exact_sources()
    {
        var snapshot = Snapshot(4);
        var chapters = PublicationSourcebookService.Assign(snapshot, "Journeys | journey\nCommunities | community");
        var target = PublicationSourcebookService.Targets(snapshot, chapters)[0];
        var proposal = PublicationEditorialProposalService.Create(snapshot, target.Id, target.SourceUnitIds, "Connected prose.", DateTimeOffset.UtcNow, sourcebookTarget: target);
        PublicationEditorialProposalService.Validate(snapshot, proposal);
        Assert.Throws<ArgumentException>(() => PublicationEditorialProposalService.Validate(snapshot, proposal with { TargetTitle = "Changed" }));
        Assert.Throws<ArgumentException>(() => PublicationEditorialProposalService.Validate(snapshot, proposal with { SourceUnitIds = ["unknown"] }));
        Assert.Throws<ArgumentException>(() => PublicationEditorialProposalService.Validate(snapshot with { Id = "other" }, proposal));
    }

    [Fact]
    public void Edition_uses_only_approved_prose_preserves_fallback_and_serializes_outline()
    {
        var snapshot = Snapshot(4);
        var chapters = PublicationSourcebookService.Assign(snapshot, "Journeys | journey\nCommunities | community");
        var target = PublicationSourcebookService.Targets(snapshot, chapters)[0];
        var proposal = PublicationEditorialProposalService.Create(snapshot, target.Id, target.SourceUnitIds, "Journey rules in connected prose, including every exception.", DateTimeOffset.UtcNow, sourcebookTarget: target);
        var approval = PublicationEditorialProposalService.Decide(proposal, PublicationEditorialDecisionKind.Approved, null, DateTimeOffset.UtcNow);
        var initial = PublicationEditionService.CreateInitial(snapshot, DateTimeOffset.UtcNow);
        var request = new PublicationEditionRevisionRequest("My Book", null, initial.SectionOrder, initial.IncludedSectionIds, initial.EntitySectionOrder, false,
            EditorialSelections: [new(target.Id, proposal.Id, proposal.Revision, approval.Id, target.SourceUnitIds)], SourcebookChapters: chapters);
        var edition = PublicationEditionService.CreateRevision(snapshot, request, null, DateTimeOffset.UtcNow, [proposal], [approval]);
        Assert.Contains("## Contents", edition.Markdown);
        Assert.Contains("## Journeys", edition.Markdown);
        Assert.Contains("Journey rules in connected prose", edition.Markdown);
        Assert.Contains("A community gains one bond", edition.Markdown);
        Assert.DoesNotContain("rule:", edition.Markdown);
        Assert.Contains("sourcebookCoverage", edition.ManifestJson);
        var restored = JsonSerializer.Deserialize<PublicationEdition>(JsonSerializer.Serialize(edition))!;
        Assert.Equal(2, restored.SourcebookChapters!.Count);
        Assert.Throws<InvalidOperationException>(() => PublicationEditionService.CreateRevision(snapshot, request, null, DateTimeOffset.UtcNow, [proposal], []));
    }
}
