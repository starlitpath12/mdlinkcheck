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

    public static List<Link> ExtractLinks(string markdown)
    {
        var rawLines = markdown.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

        // Ignore fenced code blocks and mask inline code so links inside code
        // are not treated as document links.
        var lines = new string[rawLines.Length];
        var inCodeFence = false;
        var fenceChar = '\0';
        var fenceLength = 0;

        for (var i = 0; i < rawLines.Length; i++)
        {
            var line = rawLines[i];
            var trimmed = line.TrimStart();
            var indentation = line.Length - trimmed.Length;

            if (!inCodeFence && indentation <= 3 &&
                (trimmed.StartsWith("```", StringComparison.Ordinal) ||
                 trimmed.StartsWith("~~~", StringComparison.Ordinal)))
            {
                fenceChar = trimmed[0];
                fenceLength = 0;
                while (fenceLength < trimmed.Length && trimmed[fenceLength] == fenceChar)
                {
                    fenceLength++;
                }

                if (fenceLength >= 3)
                {
                    inCodeFence = true;
                    lines[i] = string.Empty;
                    continue;
                }
            }

            if (inCodeFence)
            {
                var isClosingFence = indentation <= 3 &&
                    trimmed.Length > 0 &&
                    trimmed[0] == fenceChar;

                if (isClosingFence)
                {
                    var closingLength = 0;
                    while (closingLength < trimmed.Length && trimmed[closingLength] == fenceChar)
                    {
                        closingLength++;
                    }

                    var rest = trimmed.Substring(closingLength);
                    if (closingLength >= fenceLength && string.IsNullOrWhiteSpace(rest))
                    {
                        inCodeFence = false;
                        fenceChar = '\0';
                        fenceLength = 0;
                        lines[i] = string.Empty;
                        continue;
                    }
                }

                lines[i] = string.Empty;
                continue;
            }

            lines[i] = MaskInlineCode(line);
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

    private static string MaskInlineCode(string line)
    {
        var chars = line.ToCharArray();
        var i = 0;

        while (i < chars.Length)
        {
            if (chars[i] != '`')
            {
                i++;
                continue;
            }

            var start = i;
            var openerLength = 0;
            while (i < chars.Length && chars[i] == '`')
            {
                openerLength++;
                i++;
            }

            var foundClosing = false;
            var j = i;
            while (j < chars.Length)
            {
                if (chars[j] == '`')
                {
                    var k = j;
                    var closerLength = 0;
                    while (k < chars.Length && chars[k] == '`')
                    {
                        closerLength++;
                        k++;
                    }

                    if (closerLength == openerLength)
                    {
                        foundClosing = true;
                        for (var p = start; p < k; p++)
                        {
                            chars[p] = ' ';
                        }
                        i = k;
                        break;
                    }

                    j = k;
                }
                else
                {
                    j++;
                }
            }

            if (!foundClosing)
            {
                i = start + openerLength;
            }
        }

        return new string(chars);
    }
}
