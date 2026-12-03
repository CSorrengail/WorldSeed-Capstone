using WorldSeed.RuleDrafting;

namespace WorldSeed.RuleDrafting.Tests;

public class AnchoredCitationOwnershipTests
{
    private const string Response = """
        {"action":"presentDraft","draft":{"title":"Checks","intent":"Resolve checks.","rules":[
        {"id":"rule-001","name":"Trigger","kind":"rule","text":"Make a check when uncertain.",
        "sourceNoteIds":["source-expansion"],"sourceSupport":[{"sourceNoteId":"source-expansion","passageIds":["answer-1:p001"]}]}],
        "concepts":[],"assumptions":[],"openQuestions":[],"exclusions":[]}}
        """;

    [Fact]
    public void Verified_passage_ownership_replaces_inconsistent_repeated_source_ids()
    {
        var text = new Dictionary<string, string> { ["source-expansion"] = "Develop checks.", ["answer-1"] = "Make a check when uncertain." };
        var turn = new RuleDraftJsonParser().Parse(Response, text.Keys.ToHashSet(), text, SourcePassageCatalog.Create(text));
        var rule = Assert.Single(turn.Draft!.Rules);
        Assert.Equal(["answer-1"], rule.SourceNoteIds);
        Assert.Equal("answer-1", Assert.Single(rule.SourceSupport).SourceNoteId);
        Assert.Equal(text["answer-1"], rule.SourceSupport[0].Excerpt);
    }

    [Fact]
    public void Unknown_passage_and_disallowed_verified_owner_still_fail()
    {
        var parser = new RuleDraftJsonParser();
        var text = new Dictionary<string, string> { ["answer-1"] = "Make a check when uncertain." };
        Assert.Throws<RuleDraftFormatException>(() => parser.Parse(Response, new HashSet<string> { "source-expansion" }, text, SourcePassageCatalog.Create(text)));
        Assert.Throws<RuleDraftFormatException>(() => parser.Parse(Response, text.Keys.ToHashSet(), text, []));
    }
}
