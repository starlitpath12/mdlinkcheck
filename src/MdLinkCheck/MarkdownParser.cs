using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace MdLinkCheck;

public sealed record Link(string Url, string Text, int Line, bool IsImage);

public static class MarkdownParser
{
    public static List<Link> ExtractLinks(string? markdown)
    {
        var result = new List<Link>();
        if (string.IsNullOrEmpty(markdown))
        {
            return result;
        }

        var text = markdown.Replace("\r\n", "\n").Replace("\r", "\n");
        var lines = text.Split('\n');
        var codeLines = GetCodeBlockLines(lines);
        var sanitizedLines = StripHtmlComments(lines);

        var definitions = new Dictionary<string, string>(StringComparer.Ordinal);

        // First pass: collect reference definitions, respecting code blocks.
        for (var i = 0; i < lines.Length; i++)
        {
            if (codeLines[i])
            {
                continue;
            }

            if (TryParseDefinition(sanitizedLines[i], out var label, out var url))
            {
                var key = NormalizeLabel(label);
                if (!definitions.ContainsKey(key))
                {
                    definitions[key] = url;
                }
            }
        }

        // Second pass: extract links, again respecting code blocks.
        for (var i = 0; i < lines.Length; i++)
        {
            var line = sanitizedLines[i];
            if (codeLines[i])
            {
                continue;
            }
            if (TryParseDefinition(line, out _, out _))
            {
                continue;
            }

            var codeSpans = GetCodeSpans(line);
            var lineNumber = i + 1;
            ExtractFromLine(line, lineNumber, codeSpans, definitions, result);
        }

        return result;
    }

    private static string[] StripHtmlComments(string[] lines)
    {
        var result = new string[lines.Length];
        var inComment = false;

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var codeSpans = GetCodeSpans(line);
            var builder = new StringBuilder(line.Length);
            var pos = 0;

            if (inComment)
            {
                var end = IndexOfHtmlCommentEnd(line, 0, codeSpans);
                if (end < 0)
                {
                    result[i] = new string(' ', line.Length);
                    continue;
                }

                builder.Append(' ', end + 3);
                pos = end + 3;
                inComment = false;
            }

            while (pos < line.Length)
            {
                var start = IndexOfHtmlCommentStart(line, pos, codeSpans);
                if (start < 0)
                {
                    builder.Append(line, pos, line.Length - pos);
                    break;
                }

                builder.Append(line, pos, start - pos);
                var end = IndexOfHtmlCommentEnd(line, start + 4, codeSpans);
                if (end < 0)
                {
                    builder.Append(' ', line.Length - start);
                    inComment = true;
                    pos = line.Length;
                    break;
                }

                builder.Append(' ', end + 3 - start);
                pos = end + 3;
            }

            if (builder.Length < line.Length)
            {
                builder.Append(' ', line.Length - builder.Length);
            }

            result[i] = builder.ToString();
        }

        return result;
    }

    private static int IndexOfHtmlCommentEnd(string line, int startIndex, List<(int Start, int End)> codeSpans)
    {
        var pos = startIndex;
        while (true)
        {
            var found = IndexOfOutsideCodeSpans(line, "-->", pos, codeSpans);
            if (found < 0)
            {
                return -1;
            }

            if (!IsEscaped(line, found))
            {
                return found;
            }

            pos = found + 3;
        }
    }

    private static int IndexOfOutsideCodeSpans(string line, string needle, int startIndex, List<(int Start, int End)> codeSpans)
    {
        var pos = startIndex;
        while (pos <= line.Length)
        {
            var found = line.IndexOf(needle, pos, StringComparison.Ordinal);
            if (found < 0)
            {
                return -1;
            }

            if (!IsInCodeSpan(found, codeSpans))
            {
                return found;
            }

            var span = codeSpans.FirstOrDefault(s => found >= s.Start && found < s.End);
            pos = span == default ? found + 1 : span.End;
        }

        return -1;
    }

    private static int IndexOfHtmlCommentStart(string line, int startIndex, List<(int Start, int End)> codeSpans)
    {
        var pos = startIndex;
        while (true)
        {
            var found = IndexOfOutsideCodeSpans(line, "<!--", pos, codeSpans);
            if (found < 0)
            {
                return -1;
            }

            if (!IsEscaped(line, found))
            {
                return found;
            }

            pos = found + 4;
        }
    }

    private static bool IsEscaped(string line, int index)
    {
        var backslashes = 0;
        var i = index - 1;
        while (i >= 0 && line[i] == '\\')
        {
            backslashes++;
            i--;
        }

        return backslashes % 2 == 1;
    }

    private static bool[] GetCodeBlockLines(string[] lines)
    {
        var result = new bool[lines.Length];
        var inFence = false;
        var fenceChar = '\0';
        var fenceLen = 0;
        var inIndented = false;
        var previousBlank = true;

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var blank = string.IsNullOrWhiteSpace(line);

            if (inFence)
            {
                if (HandleFenceLine(line, ref inFence, ref fenceChar, ref fenceLen, out _))
                {
                    result[i] = true;
                    previousBlank = false;
                    continue;
                }

                result[i] = true;
                previousBlank = blank;
                continue;
            }

            if (inIndented)
            {
                var indented = IsIndentedCodeLine(line);
                if (blank || indented)
                {
                    result[i] = true;
                    previousBlank = blank;
                    continue;
                }

                inIndented = false;
            }

            if (HandleFenceLine(line, ref inFence, ref fenceChar, ref fenceLen, out _))
            {
                result[i] = true;
                previousBlank = false;
                continue;
            }

            var isIndented = IsIndentedCodeLine(line);
            if (isIndented && previousBlank && !blank)
            {
                inIndented = true;
                result[i] = true;
                previousBlank = blank;
                continue;
            }

            result[i] = false;
            previousBlank = blank;
        }

        return result;
    }

    private static bool IsIndentedCodeLine(string line)
    {
        if (string.IsNullOrEmpty(line))
        {
            return false;
        }

        var column = 0;
        foreach (var c in line)
        {
            if (c == ' ')
            {
                column++;
            }
            else if (c == '\t')
            {
                column = (column / 4 + 1) * 4;
            }
            else
            {
                break;
            }
        }

        return column >= 4;
    }

    private static int LeadingColumns(string line)
    {
        var columns = 0;
        foreach (var c in line)
        {
            if (c == ' ')
            {
                columns++;
            }
            else if (c == '\t')
            {
                columns = (columns / 4 + 1) * 4;
            }
            else
            {
                break;
            }
        }

        return columns;
    }

    private static void ExtractFromLine(string line, int lineNumber, List<(int Start, int End)> codeSpans, Dictionary<string, string> definitions, List<Link> result)
    {
        var n = line.Length;
        var i = 0;
        while (i < n)
        {
            if (IsInCodeSpan(i, codeSpans))
            {
                i++;
                continue;
            }

            if (line[i] == '\\' && i + 1 < n)
            {
                i += 2;
                continue;
            }

            if (line[i] == '<')
            {
                var next = TryExtractAutolink(line, i, codeSpans, lineNumber, result);
                i = next > i ? next : i + 1;
                continue;
            }

            if (line[i] == '!' && i + 1 < n && line[i + 1] == '[')
            {
                var next = TryExtractLink(line, i, true, codeSpans, lineNumber, definitions, result);
                i = next > i ? next : i + 1;
                continue;
            }

            if (line[i] == '[')
            {
                var next = TryExtractLink(line, i, false, codeSpans, lineNumber, definitions, result);
                i = next > i ? next : i + 1;
                continue;
            }

            i++;
        }
    }

    private static int TryExtractLink(string line, int start, bool isImage, List<(int Start, int End)> codeSpans, int lineNumber, Dictionary<string, string> definitions, List<Link> result)
    {
        var n = line.Length;
        var bracketStart = isImage ? start + 1 : start;
        if (bracketStart >= n || line[bracketStart] != '[')
        {
            return start + 1;
        }

        if (IsInCodeSpan(bracketStart, codeSpans))
        {
            return start + 1;
        }

        var depth = 1;
        var pos = bracketStart + 1;
        while (pos < n && depth > 0)
        {
            if (IsInCodeSpan(pos, codeSpans))
            {
                pos++;
                continue;
            }

            if (line[pos] == '\\' && pos + 1 < n)
            {
                pos += 2;
                continue;
            }

            if (line[pos] == '[')
            {
                depth++;
            }
            else if (line[pos] == ']')
            {
                depth--;
            }
            pos++;
        }

        if (depth != 0)
        {
            return start + 1;
        }

        var closeBracket = pos - 1;
        var text = line.Substring(bracketStart + 1, closeBracket - bracketStart - 1);

        var p = closeBracket + 1;
        while (p < n && char.IsWhiteSpace(line[p]))
        {
            p++;
        }

        if (p < n && line[p] == '(')
        {
            var (url, end) = ParseInlineDestination(line, p);
            if (!string.IsNullOrWhiteSpace(url))
            {
                result.Add(new Link(url, text, lineNumber, isImage));
            }
            return end > p ? end : p + 1;
        }

        if (p < n && line[p] == '[')
        {
            var labelOpen = p;
            var lpos = p + 1;
            var ldepth = 1;
            while (lpos < n && ldepth > 0)
            {
                if (IsInCodeSpan(lpos, codeSpans))
                {
                    lpos++;
                    continue;
                }

                if (line[lpos] == '\\' && lpos + 1 < n)
                {
                    lpos += 2;
                    continue;
                }

                if (line[lpos] == '[')
                {
                    ldepth++;
                }
                else if (line[lpos] == ']')
                {
                    ldepth--;
                }
                lpos++;
            }

            if (ldepth == 0)
            {
                var labelClose = lpos - 1;
                var label = line.Substring(labelOpen + 1, labelClose - labelOpen - 1);
                if (string.IsNullOrWhiteSpace(label))
                {
                    label = text;
                }

                var key = NormalizeLabel(label);
                if (definitions.TryGetValue(key, out var url))
                {
                    result.Add(new Link(url, text, lineNumber, isImage));
                }
                return labelClose + 1;
            }

            return closeBracket + 1;
        }

        var shortcutKey = NormalizeLabel(text);
        if (definitions.TryGetValue(shortcutKey, out var shortcutUrl))
        {
            result.Add(new Link(shortcutUrl, text, lineNumber, isImage));
        }
        return closeBracket + 1;
    }

    private static (string Url, int End) ParseInlineDestination(string line, int openParenIndex)
    {
        var n = line.Length;
        var pos = openParenIndex + 1;
        while (pos < n && char.IsWhiteSpace(line[pos]))
        {
            pos++;
        }

        string url;
        if (pos < n && line[pos] == '<')
        {
            pos++; // Skip the opening angle bracket.
            var builder = new StringBuilder();
            var foundClosing = false;
            while (pos < n)
            {
                if (line[pos] == '\\' && pos + 1 < n && IsPunctuation(line[pos + 1]))
                {
                    builder.Append(line[pos + 1]);
                    pos += 2;
                    continue;
                }

                if (line[pos] == '>')
                {
                    foundClosing = true;
                    pos++;
                    break;
                }

                builder.Append(line[pos]);
                pos++;
            }

            if (!foundClosing)
            {
                return (string.Empty, openParenIndex + 1);
            }

            url = builder.ToString();
        }
        else
        {
            var start = pos;
            var depth = 0;
            while (pos < n)
            {
                var c = line[pos];
                if (c == '\\' && pos + 1 < n && IsPunctuation(line[pos + 1]))
                {
                    pos += 2;
                    continue;
                }

                if (c == '(')
                {
                    depth++;
                    pos++;
                }
                else if (c == ')')
                {
                    if (depth == 0)
                    {
                        break;
                    }
                    depth--;
                    pos++;
                }
                else if (char.IsWhiteSpace(c))
                {
                    break;
                }
                else
                {
                    pos++;
                }
            }
            url = UnescapeBackslashes(line.Substring(start, pos - start));
        }

        while (pos < n && char.IsWhiteSpace(line[pos]))
        {
            pos++;
        }

        if (pos < n && (line[pos] == '"' || line[pos] == '\'' || line[pos] == '('))
        {
            var close = line[pos] == '(' ? ')' : line[pos];
            pos++;
            while (pos < n && line[pos] != close)
            {
                if (line[pos] == '\\' && pos + 1 < n)
                {
                    pos += 2;
                }
                else
                {
                    pos++;
                }
            }
            if (pos < n)
            {
                pos++;
            }
        }

        while (pos < n && char.IsWhiteSpace(line[pos]))
        {
            pos++;
        }

        if (pos < n && line[pos] == ')')
        {
            pos++;
            return (url.Trim(), pos);
        }

        return (string.Empty, openParenIndex + 1);
    }

    private static bool TryParseDefinition(string line, out string label, out string url)
    {
        label = string.Empty;
        url = string.Empty;

        var trimmed = line.TrimStart();
        if (LeadingColumns(line) > 3 || trimmed.Length == 0 || trimmed[0] != '[')
        {
            return false;
        }

        var close = -1;
        for (var j = 1; j < trimmed.Length; j++)
        {
            if (trimmed[j] == '\\' && j + 1 < trimmed.Length && IsPunctuation(trimmed[j + 1]))
            {
                j++;
                continue;
            }
            if (trimmed[j] == ']')
            {
                close = j;
                break;
            }
        }

        if (close < 1)
        {
            return false;
        }
        if (close + 1 >= trimmed.Length || trimmed[close + 1] != ':')
        {
            return false;
        }

        label = trimmed.Substring(1, close - 1);
        if (string.IsNullOrWhiteSpace(label))
        {
            return false;
        }

        var rest = trimmed.Substring(close + 2).Trim();
        if (string.IsNullOrWhiteSpace(rest))
        {
            return false;
        }

        if (rest.StartsWith("<", StringComparison.Ordinal))
        {
            var builder = new StringBuilder();
            var j = 1;
            var foundClosing = false;
            while (j < rest.Length)
            {
                if (rest[j] == '\\' && j + 1 < rest.Length && IsPunctuation(rest[j + 1]))
                {
                    builder.Append(rest[j + 1]);
                    j += 2;
                    continue;
                }

                if (rest[j] == '>')
                {
                    foundClosing = true;
                    j++;
                    break;
                }

                builder.Append(rest[j]);
                j++;
            }

            if (!foundClosing)
            {
                return false;
            }

            url = builder.ToString();
        }
        else
        {
            var whitespace = -1;
            for (var j = 0; j < rest.Length; j++)
            {
                if (rest[j] == '\\' && j + 1 < rest.Length && IsPunctuation(rest[j + 1]))
                {
                    j++;
                    continue;
                }
                if (rest[j] == ' ' || rest[j] == '\t')
                {
                    whitespace = j;
                    break;
                }
            }

            var rawUrl = whitespace < 0 ? rest : rest.Substring(0, whitespace);
            url = UnescapeBackslashes(rawUrl);
        }

        url = url.Trim();
        return !string.IsNullOrWhiteSpace(url);
    }

    private static string NormalizeLabel(string label)
    {
        return string.Join(" ", UnescapeBackslashes(label).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
    }

    private static List<(int Start, int End)> GetCodeSpans(string line)
    {
        var result = new List<(int Start, int End)>();
        var n = line.Length;
        var i = 0;
        while (i < n)
        {
            if (line[i] == '\\')
            {
                var precedingBackslashes = 0;
                while (i - precedingBackslashes - 1 >= 0 && line[i - precedingBackslashes - 1] == '\\')
                {
                    precedingBackslashes++;
                }

                if (precedingBackslashes % 2 == 0 && i + 1 < n && line[i + 1] == '`')
                {
                    i += 2;
                    continue;
                }
            }

            if (line[i] != '`')
            {
                i++;
                continue;
            }

            var start = i;
            while (i < n && line[i] == '`')
            {
                i++;
            }
            var openLen = i - start;

            var j = i;
            var found = false;
            while (j < n)
            {
                if (line[j] == '`')
                {
                    var runStart = j;
                    while (j < n && line[j] == '`')
                    {
                        j++;
                    }
                    if (j - runStart >= openLen)
                    {
                        found = true;
                        break;
                    }
                }
                else
                {
                    j++;
                }
            }

            if (found)
            {
                result.Add((start, j));
                i = j;
            }
            else
            {
                i = start + openLen;
            }
        }

        return result;
    }

    private static bool IsInCodeSpan(int index, List<(int Start, int End)> codeSpans)
    {
        foreach (var (start, end) in codeSpans)
        {
            if (index >= start && index < end)
            {
                return true;
            }
        }
        return false;
    }

    private static bool OverlapsCodeSpan(int start, int end, List<(int Start, int End)> codeSpans)
    {
        foreach (var (spanStart, spanEnd) in codeSpans)
        {
            if (start < spanEnd && spanStart < end)
            {
                return true;
            }
        }
        return false;
    }

    private static bool HandleFenceLine(string line, ref bool inFence, ref char fenceChar, ref int fenceLen, out bool isFenceLine)
    {
        isFenceLine = false;
        var trimmed = line.TrimStart();
        if (LeadingColumns(line) > 3 || trimmed.Length < 3)
        {
            return false;
        }

        var c = trimmed[0];
        if (c != '`' && c != '~')
        {
            return false;
        }

        var count = 0;
        while (count < trimmed.Length && trimmed[count] == c)
        {
            count++;
        }
        if (count < 3)
        {
            return false;
        }

        if (!inFence)
        {
            inFence = true;
            fenceChar = c;
            fenceLen = count;
            isFenceLine = true;
            return true;
        }

        if (c == fenceChar && count >= fenceLen && trimmed.Substring(count).Trim().Length == 0)
        {
            inFence = false;
            fenceChar = '\0';
            fenceLen = 0;
            isFenceLine = true;
            return true;
        }

        return false;
    }

    private static int TryExtractAutolink(string line, int start, List<(int Start, int End)> codeSpans, int lineNumber, List<Link> result)
    {
        if (IsInCodeSpan(start, codeSpans))
        {
            return start;
        }

        var endAngle = line.IndexOf('>', start + 1);
        if (endAngle < 0)
        {
            return start;
        }

        var content = line.Substring(start + 1, endAngle - start - 1);
        if (content.Length == 0 || content.Contains('<') ||
            content.IndexOfAny(new[] { ' ', '\t', '\r', '\n' }) >= 0)
        {
            return start;
        }

        string? url = null;
        if (IsAutolinkUri(content))
        {
            url = content;
        }
        else if (IsAutolinkEmail(content))
        {
            url = "mailto:" + content;
        }

        if (url is null)
        {
            return start;
        }

        if (OverlapsCodeSpan(start, endAngle + 1, codeSpans))
        {
            return start;
        }

        result.Add(new Link(url, content, lineNumber, false));
        return endAngle + 1;
    }

    private static bool IsAutolinkUri(string content)
    {
        var colon = content.IndexOf(':');
        if (colon < 2 || colon > 32)
        {
            return false;
        }

        var scheme = content.Substring(0, colon);
        if (!char.IsLetter(scheme[0]))
        {
            return false;
        }

        for (var k = 1; k < scheme.Length; k++)
        {
            var c = scheme[k];
            if (!(char.IsLetterOrDigit(c) || c == '+' || c == '-' || c == '.'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsAutolinkEmail(string content)
    {
        var at = content.IndexOf('@');
        if (at <= 0 || at >= content.Length - 1)
        {
            return false;
        }
        if (content.IndexOf('@', at + 1) >= 0)
        {
            return false;
        }
        var domain = content.Substring(at + 1);
        return domain.Contains('.');
    }

    private static bool IsPunctuation(char c)
    {
        return "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~".Contains(c);
    }

    private static string UnescapeBackslashes(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '\\' && i + 1 < value.Length && IsPunctuation(value[i + 1]))
            {
                builder.Append(value[i + 1]);
                i++;
            }
            else
            {
                builder.Append(value[i]);
            }
        }

        return builder.ToString();
    }
}
