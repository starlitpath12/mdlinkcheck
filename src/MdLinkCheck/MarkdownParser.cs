using System.Text.RegularExpressions;

namespace MdLinkCheck;

public sealed record Link(string Url, string Text, int Line, bool IsImage);

public static class MarkdownParser
{
    // Allows balanced parentheses in URLs, such as Wikipedia links.
    private static readonly Regex InlineRegex = new(
        @"(?<img>!)?\[(?<text>[^\]]*)\]\((?<url>(?:[^()]|(?<d>\()|(?<-d>\)))+(?(d)(?!))\)",
        RegexOptions.Compiled);

    private static readonly Regex RefDefinitionRegex = new(
        @"^\s*\[(?<key>[^\]]+)\]:\s*(?<url>.+?)\s*$",
        RegexOptions.Compiled);

    private static readonly Regex RefUsageRegex = new(
        @"(?<img>!)?\[(?<text>[^\]]*)\]\[(?<ref>[^\]]+)\]",
        RegexOptions.Compiled);

    private static readonly Regex InlineCodeRegex = new(
        @"`[^`]*`",
        RegexOptions.Compiled);

    public static List<Link> ExtractLinks(string markdown)
    {
        var rawLines = markdown.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

        // Ignore fenced code blocks and mask inline code so links inside code
        // are not treated as document links.
        var lines = new string[rawLines.Length];
        var inCodeFence = false;
        for (var i = 0; i < rawLines.Length; i++)
        {
            var line = rawLines[i];
            var trimmed = line.TrimStart();
            var indentation = line.Length - trimmed.Length;
            var isFence = indentation <= 3 &&
                (trimmed.StartsWith("```", StringComparison.Ordinal) ||
                 trimmed.StartsWith("~~~", StringComparison.Ordinal));

            if (isFence)
            {
                inCodeFence = !inCodeFence;
                lines[i] = string.Empty;
                continue;
            }

            if (inCodeFence)
            {
                lines[i] = string.Empty;
                continue;
            }

            lines[i] = InlineCodeRegex.Replace(line, match => new string(' ', match.Length));
        }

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
