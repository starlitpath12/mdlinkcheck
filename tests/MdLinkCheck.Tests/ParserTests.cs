using MdLinkCheck;
using Xunit;

public class ParserTests
{
    [Fact]
    public void ExtractsInlineLinks()
    {
        var markdown = "# Title\nSee [example](https://example.com) and [doc](./doc.md).\n";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Equal(2, links.Count);
        Assert.Contains(links, link => link.Url == "https://example.com");
        Assert.Contains(links, link => link.Url == "./doc.md");
    }

    [Fact]
    public void ExtractsImages()
    {
        var links = MarkdownParser.ExtractLinks("![diagram](img.png)");

        Assert.Single(links);
        Assert.True(links[0].IsImage);
        Assert.Equal("img.png", links[0].Url);
    }

    [Fact]
    public void StripsTitles()
    {
        var links = MarkdownParser.ExtractLinks("[x](https://example.com \"title\")");

        Assert.Single(links);
        Assert.Equal("https://example.com", links[0].Url);
    }

    [Fact]
    public void ExtractsReferenceLinks()
    {
        var markdown = "Text [link][ref].\n\n[ref]: https://example.com/path";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Single(links);
        Assert.Equal("https://example.com/path", links[0].Url);
    }

    [Fact]
    public void ExtractsLinksWithParenthesesInUrl()
    {
        var links = MarkdownParser.ExtractLinks("[x](https://example.com/a_(b))");

        Assert.Single(links);
        Assert.Equal("https://example.com/a_(b)", links[0].Url);
    }

    [Fact]
    public void IgnoresLinksInFencedCodeBlocks()
    {
        var markdown = "```\n[ignored](https://example.com/missing)\n```\n[kept](./kept.md)\n";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Single(links);
        Assert.Equal("./kept.md", links[0].Url);
    }

    [Fact]
    public void IgnoresLinksInInlineCode()
    {
        var markdown = "`[ignored](https://example.com/missing)`\n[kept](./kept.md)\n";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Single(links);
        Assert.Equal("./kept.md", links[0].Url);
    }

    [Fact]
    public void IgnoresLinksInDoubleBacktickInlineCode()
    {
        var markdown = "``[ignored](https://example.com/missing)``\n[kept](./kept.md)\n";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Single(links);
        Assert.Equal("./kept.md", links[0].Url);
    }

    [Fact]
    public void IgnoresLinksInInlineCodeWithEmbeddedBackticks()
    {
        var markdown = "`` `ignored` [missing](https://example.com/missing) ``\n[kept](./kept.md)\n";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Single(links);
        Assert.Equal("./kept.md", links[0].Url);
    }

    [Fact]
    public void KeepsLinksWhenFenceMarkersDoNotMatch()
    {
        var markdown = "~~~\n```\n[ignored](https://example.com/missing)\n```\n~~~\n[kept](./kept.md)\n";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Single(links);
        Assert.Equal("./kept.md", links[0].Url);
    }

    [Fact]
    public void ExtractsCollapsedReferenceLinks()
    {
        var markdown = "Text [ref][].\n\n[ref]: https://example.com/path";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Single(links);
        Assert.Equal("https://example.com/path", links[0].Url);
    }

    [Fact]
    public void ExtractsShortcutReferenceLinks()
    {
        var markdown = "Text [ref].\n\n[ref]: https://example.com/path";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Single(links);
        Assert.Equal("https://example.com/path", links[0].Url);
    }

    [Fact]
    public void DoesNotTreatReferenceDefinitionsAsLinks()
    {
        var links = MarkdownParser.ExtractLinks("[ref]: https://example.com/path");

        Assert.Empty(links);
    }

    [Fact]
    public void DoesNotDuplicateInlineLinksAsShortcutReferences()
    {
        var markdown = "[example](https://example.com)\n\n[example]: https://other.example";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Single(links);
        Assert.Equal("https://example.com", links[0].Url);
    }

    [Fact]
    public void ExtractsLinksFromAngleBracketedDestinations()
    {
        var markdown = "[x](<https://example.com/a b> \"title\")\n[y][r]\n\n[r]: <https://example.com/c d>";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Equal(2, links.Count);
        Assert.Contains(links, link => link.Url == "https://example.com/a b");
        Assert.Contains(links, link => link.Url == "https://example.com/c d");
    }

    [Fact]
    public void DoesNotTreatEscapedBackticksAsCodeSpans()
    {
        var markdown = "\\`[missing](https://example.com/missing)\\`\n[kept](./kept.md)\n";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Equal(2, links.Count);
        Assert.Contains(links, link => link.Url == "https://example.com/missing");
        Assert.Contains(links, link => link.Url == "./kept.md");
    }

    [Fact]
    public void IgnoresLinksInHtmlComments()
    {
        var markdown = "<!-- [ignored](https://example.com/missing) -->\n[kept](./kept.md)\n";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Single(links);
        Assert.Equal("./kept.md", links[0].Url);
    }

    [Fact]
    public void IgnoresLinksInMultilineHtmlComments()
    {
        var markdown = "<!--\n[ignored](https://example.com/missing)\n-->\n[kept](./kept.md)\n";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Single(links);
        Assert.Equal("./kept.md", links[0].Url);
    }

    [Fact]
    public void KeepsLinksOutsideInlineHtmlComments()
    {
        var markdown = "[kept](./kept.md) <!-- [ignored](https://example.com/missing) -->\n";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Single(links);
        Assert.Equal("./kept.md", links[0].Url);
    }

    [Fact]
    public void KeepsLinksWhenHtmlCommentMarkerIsEscaped()
    {
        var markdown = "\\<!-- [ignored](https://example.com/missing) -->\n[kept](./kept.md)\n";
        var links = MarkdownParser.ExtractLinks(markdown);

        Assert.Equal(2, links.Count);
        Assert.Contains(links, link => link.Url == "https://example.com/missing");
        Assert.Contains(links, link => link.Url == "./kept.md");
    }
}
