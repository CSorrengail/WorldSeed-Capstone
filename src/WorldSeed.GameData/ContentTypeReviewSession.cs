using System.Text.Json.Nodes;

namespace WorldSeed.GameData;

public sealed class ContentTypeReviewSession
{
    internal string Fingerprint { get; init; } = "";
    internal JsonObject Schema { get; init; } = new();
    internal Dictionary<string, JsonObject> Types { get; init; } = new(StringComparer.Ordinal);
    internal List<ContentTypeReviewFamily> Families { get; } = [];
    internal Dictionary<string, string> Assignments { get; } = new(StringComparer.Ordinal);
    internal bool PlanReady { get; set; }
    internal List<string> Notes { get; } = [];
    internal string LastErrorOutput { get; set; } = "";
    public int TotalTypeCount => Types.Count;
    public int ReviewedTypeCount => Assignments.Count;
    public bool IsComplete => PlanReady && ReviewedTypeCount == TotalTypeCount;

    internal IReadOnlyList<ContentTypeFamilySuggestion> Suggestions() => Families.Select(family => new
    {
        Family = family,
        Sources = Assignments.Where(pair => pair.Value == family.Id && pair.Key != family.Target)
            .Select(pair => ContentTypeConsolidationSuggestionService.TypeId(Types[pair.Key])).ToArray()
    }).Where(item => item.Sources.Length > 0).Select(item => new ContentTypeFamilySuggestion(
        new(ContentTypeConsolidationSuggestionService.TypeId(Types[item.Family.Target]), item.Sources, item.Family.Name), item.Family.Reason)).ToArray();
}

internal sealed record ContentTypeReviewFamily(string Id, string Target, string Name, string Reason, IReadOnlyList<string> Examples);
public sealed record ContentTypeReviewProgress(ContentTypeReviewSession Session, string Stage, int BatchNumber, int BatchCount,
    IReadOnlyList<string> FamilyNames);
public sealed record ContentTypeReviewResult(IReadOnlyList<ContentTypeFamilySuggestion> Suggestions, ContentTypeReviewSession Session,
    bool WasStopped, IReadOnlyList<string> Warnings, string LastErrorOutput);
