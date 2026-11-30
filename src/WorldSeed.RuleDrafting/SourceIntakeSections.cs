using System.Text.RegularExpressions;

namespace WorldSeed.RuleDrafting;

/// <summary>Groups transport requests without changing saved citation anchors or source text.</summary>
public static class SourceIntakeSections
{
    public sealed record Section(int Block, string Heading);

    public static IReadOnlyDictionary<string, Section> Locate(string text, IReadOnlyList<SourcePassage> passages)
    {
        var boundaries = Regex.Matches(text, @"\r?\n[\t ]*\r?\n").Select(match => match.Index + match.Length).ToArray();
        var headings = Regex.Matches(text, @"(?m)^[\t ]*(?:\#{1,6}[\t ]+[^\r\n]+|[A-Z][A-Z /&-]{2,70}|[^\r\n.!?]{1,70}:)[\t ]*\r?$");
        var result = new Dictionary<string, Section>(StringComparer.Ordinal);
        var cursor = 0;
        foreach (var passage in passages)
        {
            var position = text.IndexOf(passage.Text, cursor, StringComparison.Ordinal);
            if (position < 0) position = cursor;
            var contentPosition = position + passage.Text.LastIndexOf('\n') + 1;
            var heading = headings.LastOrDefault(match => match.Index <= contentPosition)?.Value.Trim() ?? "Unheaded Notes";
            result[passage.Id] = new(boundaries.Count(boundary => boundary <= contentPosition), heading);
            cursor = Math.Min(text.Length, position + passage.Text.Length);
        }
        return result;
    }
}
