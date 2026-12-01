using WorldSeed.RuleDrafting;

namespace WorldSeed.RuleDrafting.Tests;

public class SourceIntakeSectionsTests
{
    [Fact]
    public void Groups_paragraphs_retains_heading_and_does_not_change_citation_ids()
    {
        const string text = "# Travel\n\nWalking costs time. Terrain changes that cost.\n\n# Rest\n\nRest restores energy.";
        var passages = SourcePassageCatalog.Create(new Dictionary<string, string> { ["source"] = text });
        var original = passages.Select(passage => passage.Id).ToArray();
        var sections = SourceIntakeSections.Locate(text, passages);
        Assert.Equal(sections[passages[0].Id].Block, sections[passages[1].Id].Block);
        Assert.Equal("# Travel", sections[passages[1].Id].Heading);
        Assert.NotEqual(sections[passages[0].Id].Block, sections[passages[^1].Id].Block);
        Assert.Equal(original, passages.Select(passage => passage.Id));
    }
}
