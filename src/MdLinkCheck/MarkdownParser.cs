using System.Text.RegularExpressions;

namespace MdLinkCheck;

public sealed record Link(string Url, string Text, int Line, bool IsImage);

public static class MarkdownParser
{
    private static readonly Regex InlineRegex = new(
        @"(?<img>!)?\[(?<text>[^\]]*)\]\((?<url>[^)]+)\)",
        RegexOptions.Compiled);

    private static readonly Regex RefDefinitionRegex = new(
        @"^\s*\[(?<key>[^\]]+)\]:\s*(?<url>.+?)\s*$",
        RegexOptions.Compiled);

    private static readonly Regex RefUsageRegex = new(
        @"(?<img>!)?\[(?<text>[^\]]*)\]\[(?<ref>[^\]]+)\]",
        RegexOptions.Compiled);

    public static List<Link> ExtractLinks(string markdown)
    {
        var lines = markdown.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

        var references = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            var match = RefDefinitionRegex.Match(line);
            if (match.Success)
            {
                var key = match.Groups["key"].Value.Trim();
                var url = match.Groups["url"].Value.Trim().Trim('<', '>', '"', '\'');
                // Strip an optional title.
                var space = url.IndexOf(' ');
                if (space > 0)
                {
                    url = url.Substring(0, space).Trim('<', '>', '"', '\'');
                }
                references[key] = url;
            }
        }

        var result = new List<Link>();
        for (var i = 0; i < lines.Length; i++)
        {
            foreach (Match match in InlineRegex.Matches(lines[i]))
            {
                var url = match.Groups["url"].Value.Trim();
                var space = url.IndexOf(' ');
                if (space > 0)
                {
                    url = url.Substring(0, space).Trim('<', '>', '"', '\'');
                }
                else
                {
                    url = url.Trim('<', '>', '"', '\'');
                }

                result.Add(new Link(
                    url,
                    match.Groups["text"].Value,
                    i + 1,
                    match.Groups["img"].Value == "!"));
            }

            foreach (Match match in RefUsageRegex.Matches(lines[i]))
            {
                var key = match.Groups["ref"].Value.Trim();
                if (references.TryGetValue(key, out var url))
                {
                    result.Add(new Link(url, match.Groups["text"].Value, i + 1, match.Groups["img"].Value == "!"));
                }
            }
        }

        return result;
    }
}
