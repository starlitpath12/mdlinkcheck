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
}
