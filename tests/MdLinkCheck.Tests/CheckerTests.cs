using MdLinkCheck;
using Xunit;

public class CheckerTests
{
    [Fact]
    public async Task RelativeExistingFileIsOk()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var markdownPath = Path.Combine(directory, "a.md");
            File.WriteAllText(Path.Combine(directory, "b.md"), "content");
            File.WriteAllText(markdownPath, "content");

            var checker = new LinkChecker(directory);
            var link = new Link("./b.md", "text", 1, false);
            var result = await checker.CheckAsync(link, markdownPath);

            Assert.Equal(LinkChecker.Status.Ok, result.Status);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RelativeMissingFileIsBroken()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var markdownPath = Path.Combine(directory, "a.md");
            File.WriteAllText(markdownPath, "content");

            var checker = new LinkChecker(directory);
            var link = new Link("./nope.md", "text", 1, false);
            var result = await checker.CheckAsync(link, markdownPath);

            Assert.Equal(LinkChecker.Status.Broken, result.Status);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RelativeLinkResolvedAgainstBaseDirectoryWhenFileHasNoDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "b.md"), "content");

            var checker = new LinkChecker(directory);
            var link = new Link("./b.md", "text", 1, false);
            var result = await checker.CheckAsync(link, "a.md");

            Assert.Equal(LinkChecker.Status.Ok, result.Status);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RelativeLinkResolvedAgainstBaseDirectoryForRelativeFilePath()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(directory, "sub"));
        try
        {
            File.WriteAllText(Path.Combine(directory, "sub", "b.md"), "content");

            var checker = new LinkChecker(directory);
            var link = new Link("./b.md", "text", 1, false);
            var result = await checker.CheckAsync(link, "sub/a.md");

            Assert.Equal(LinkChecker.Status.Ok, result.Status);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Classification()
    {
        Assert.True(LinkChecker.IsHttp("https://example.com"));
        Assert.False(LinkChecker.IsHttp("./a.md"));
        Assert.True(LinkChecker.IsMailto("mailto:a@b.com"));
    }
}
