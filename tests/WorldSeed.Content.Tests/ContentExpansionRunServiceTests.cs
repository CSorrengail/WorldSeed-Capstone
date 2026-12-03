using System.Text.Json.Nodes;
using WorldSeed.Content;
using WorldSeed.GameData;

namespace WorldSeed.Content.Tests;

public sealed class ContentExpansionRunServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_accepts_arbitrary_schema_types_and_ordered_dependencies()
    {
        var run = CreateRun();

        Assert.Equal(["factions", "creatures"], run.Stages.Select(stage => stage.Id));
        Assert.Equal(["factions"], run.Stages[1].DependsOnStageIds);
        Assert.DoesNotContain("monster", run.Stages.Select(stage => stage.EntityTypeId));
    }

    [Fact]
    public void Create_rejects_unknown_types_and_forward_dependencies()
    {
        var schema = Schema();
        Assert.Throws<ArgumentException>(() => ContentExpansionRunService.Create("project", "Run", schema, "rules", 2,
            [new("unknown", "spell", 1, "Create one.", [])], Now));
        Assert.Throws<ArgumentException>(() => ContentExpansionRunService.Create("project", "Run", schema, "rules", 2,
            [new("creatures", "creature", 1, "Create one.", ["factions"]), new("factions", "faction", 1, "Create one.", [])], Now));
    }

    [Fact]
    public void Downstream_stage_stays_blocked_until_every_dependency_entry_is_applied()
    {
        var run = CreateRun();
        var factionOne = Proposal("faction-one", "faction");
        var factionTwo = Proposal("faction-two", "faction");
        var links = new[]
        {
            ContentExpansionRunService.LinkProposal(run, "factions", factionOne, [], [factionOne], [], Now),
            ContentExpansionRunService.LinkProposal(run, "factions", factionTwo,
                [new("content-expansion-link-x", "project", run.Id, "factions", 1, factionOne.Id, 1, Now)], [factionOne, factionTwo], [], Now)
        };
        var firstApplication = Applied(factionOne);

        var partial = ContentExpansionRunService.Evaluate(run, links, [factionOne, factionTwo], [firstApplication]);
        Assert.Equal(ContentExpansionStageState.AwaitingDesignerReview, partial.Stages[0].State);
        Assert.Equal(ContentExpansionStageState.BlockedByDependencies, partial.Stages[1].State);
        Assert.Null(partial.NextStageId);

        var complete = ContentExpansionRunService.Evaluate(run, links, [factionOne, factionTwo], [firstApplication, Applied(factionTwo)]);
        Assert.Equal(ContentExpansionStageState.Complete, complete.Stages[0].State);
        Assert.Equal(ContentExpansionStageState.ReadyToGenerate, complete.Stages[1].State);
        Assert.Equal("creatures", complete.NextStageId);
    }

    [Fact]
    public void Rejected_slots_are_resolved_as_rejected_and_never_unlock_dependencies()
    {
        var run = CreateRun();
        var one = Proposal("one", "faction");
        var two = Proposal("two", "faction");
        var links = new[] { ContentExpansionRunService.LinkProposal(run, "factions", one, [], [one, two], [], Now),
            new ContentExpansionProposalLink("link2", "project", run.Id, "factions", 2, two.Id, two.Version, Now) };
        var decisions = new[] { ContentProposalLifecycleService.Decide(one, ContentProposalDecisionKind.Rejected, "Different direction.", Now),
            ContentProposalLifecycleService.Decide(two, ContentProposalDecisionKind.Rejected, "Different direction.", Now) };
        var result = ContentExpansionRunService.Evaluate(run, links, [one, two], [], decisions);
        Assert.Equal(ContentExpansionStageState.Rejected, result.Stages[0].State);
        Assert.Equal(2, result.Stages[0].RejectedCount);
        Assert.Equal(ContentExpansionStageState.BlockedByRejection, result.Stages[1].State);
        Assert.True(result.HasRejections);
        Assert.False(result.IsComplete);
        Assert.Null(result.NextStageId);
    }

    [Fact]
    public void Only_latest_exact_project_and_version_decisions_count_and_applications_remain_complete()
    {
        var run = ContentExpansionRunService.Create("project", "Single", Schema(), "rules", 2, [new("single", "faction", 1, "Create one.", [])], Now);
        var proposal = Proposal("one", "faction");
        var link = ContentExpansionRunService.LinkProposal(run, "single", proposal, [], [proposal], [], Now);
        var rejected = ContentProposalLifecycleService.Decide(proposal, ContentProposalDecisionKind.Rejected, null, Now);
        ContentExpansionRunProgress Evaluate(params ContentProposalDecision[] decisions) => ContentExpansionRunService.Evaluate(run, [link], [proposal], [], decisions);
        Assert.Equal(0, Evaluate(rejected with { ProjectId = "other" }, rejected with { ProposalVersion = 99 }).Stages[0].RejectedCount);
        var approval = rejected with { Kind = ContentProposalDecisionKind.Approved, CreatedAt = Now.AddMinutes(1) };
        Assert.Equal(ContentExpansionStageState.AwaitingDesignerReview, Evaluate(approval, rejected).Stages[0].State);
        var applied = ContentExpansionRunService.Evaluate(run, [link], [proposal], [Applied(proposal)], [rejected]);
        Assert.True(applied.IsComplete);
        Assert.Equal(0, applied.Stages[0].RejectedCount);
    }

    [Fact]
    public void Mixed_rejected_and_pending_slots_still_require_review_and_independent_stages_can_continue()
    {
        var run = CreateRun();
        var one = Proposal("one", "faction");
        var two = Proposal("two", "faction");
        var links = new[] { new ContentExpansionProposalLink("link1", "project", run.Id, "factions", 1, one.Id, 1, Now),
            new ContentExpansionProposalLink("link2", "project", run.Id, "factions", 2, two.Id, 1, Now) };
        var rejection = ContentProposalLifecycleService.Decide(one, ContentProposalDecisionKind.Rejected, null, Now);
        var pending = ContentExpansionRunService.Evaluate(run, links, [one, two], [], [rejection]);
        Assert.Equal(ContentExpansionStageState.AwaitingDesignerReview, pending.Stages[0].State);
        Assert.Equal(1, pending.Stages[0].RejectedCount);
        var independent = run with { Stages = [run.Stages[0], run.Stages[1] with { DependsOnStageIds = [] }] };
        var resolved = ContentExpansionRunService.Evaluate(independent, links, [one, two], [Applied(two)], [rejection]);
        Assert.Equal(ContentExpansionStageState.Rejected, resolved.Stages[0].State);
        Assert.Equal("creatures", resolved.NextStageId);
    }

    [Fact]
    public void Stale_context_explains_recovery_and_never_relaxes_exact_revision_bindings()
    {
        var schema = Schema();
        var issue = ContentExpansionRunService.ContextIssue(schema, "rules", 3);
        Assert.Contains("Revision 2", issue);
        Assert.Contains("Revision 3", issue);
        Assert.Contains("Review And Activate", issue);
        Assert.Null(ContentExpansionRunService.ContextIssue(schema, "rules", 2));
        Assert.Throws<ArgumentException>(() => ContentExpansionRunService.Create("project", "Run", schema, "rules", 3, CreateRun().Stages, Now));
        Assert.Contains("Older Schema", ContentExpansionRunService.ContextIssue(schema with { Revision = 4 }, "rules", 2, CreateRun()));
    }

    [Fact]
    public void Linking_never_approves_applies_or_overfills_a_stage()
    {
        var run = CreateRun();
        var proposals = new[] { Proposal("one", "faction"), Proposal("two", "faction"), Proposal("three", "faction") };
        var first = ContentExpansionRunService.LinkProposal(run, "factions", proposals[0], [], proposals, [], Now);
        var second = ContentExpansionRunService.LinkProposal(run, "factions", proposals[1], [first], proposals, [], Now);

        Assert.Equal(1, first.Ordinal);
        Assert.Equal(2, second.Ordinal);
        Assert.Throws<InvalidOperationException>(() => ContentExpansionRunService.LinkProposal(run, "factions", proposals[2], [first, second], proposals, [], Now));
        Assert.Throws<InvalidOperationException>(() => ContentExpansionRunService.LinkProposal(run, "factions", proposals[0], [first], proposals, [], Now));
    }

    private static ContentExpansionRun CreateRun() => ContentExpansionRunService.Create("project", "World Expansion", Schema(), "rules", 2,
        [
            new("factions", "faction", 2, "Create two rival factions.", []),
            new("creatures", "creature", 1, "Create a creature tied to an applied faction.", ["factions"])
        ], Now);

    private static ActiveGameSchema Schema() => new("active", "project", "0.1", "Schema", """
        {"id":"schema","name":"Schema","version":"1","entityTypes":[{"id":"faction","name":"Faction","properties":[]},{"id":"creature","name":"Creature","properties":[]}]}
        """, "proposal", "rules", 2, 3, Now, Now);

    private static ContentProposal Proposal(string id, string type) => ContentProposalLifecycleService.Create("project", type,
        new JsonObject { ["id"] = id, ["entityTypeId"] = type, ["values"] = new JsonObject() }, "active", 3, "rules", 2, Now);

    private static ContentApplication Applied(ContentProposal proposal) => new(
        "application-" + proposal.Id, "project", proposal.Id, proposal.Version, "approval-" + proposal.Id,
        proposal.Candidate["id"]!.GetValue<string>(), proposal.EntityTypeId, proposal.Candidate.ToJsonString(), "fingerprint",
        "active", 3, "game-data", ContentApplicationStatus.Applied, Now, Now, Now);
}
