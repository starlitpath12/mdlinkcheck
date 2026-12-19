using MdLinkCheck;
using System.Net;
using System.Net.Http;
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
    public async Task RelativePercentEncodedPathIsDecoded()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "my file.md"), "content");

            var checker = new LinkChecker(directory);
            var link = new Link("./my%20file.md", "text", 1, false);
            var result = await checker.CheckAsync(link, Path.Combine(directory, "a.md"));

            Assert.Equal(LinkChecker.Status.Ok, result.Status);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RelativeInvalidPercentEncodedPathIsBroken()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var markdownPath = Path.Combine(directory, "a.md");
            File.WriteAllText(markdownPath, "content");

            var checker = new LinkChecker(directory);
            var link = new Link("./%ZZ.md", "text", 1, false);
            var result = await checker.CheckAsync(link, markdownPath);

            Assert.Equal(LinkChecker.Status.Broken, result.Status);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RelativePathWithInvalidCharactersIsBroken()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var markdownPath = Path.Combine(directory, "a.md");
            File.WriteAllText(markdownPath, "content");

            var checker = new LinkChecker(directory);
            var link = new Link("./a\0b.md", "text", 1, false);
            var result = await checker.CheckAsync(link, markdownPath);

            Assert.Equal(LinkChecker.Status.Broken, result.Status);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task InjectedHttpClientIsUsed()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "a.md"), "content");

            using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
            using var client = new HttpClient(handler);
            var checker = new LinkChecker(directory, client);
            var link = new Link("https://example.com/missing", "text", 1, false);
            var result = await checker.CheckAsync(link, Path.Combine(directory, "a.md"));

            Assert.Equal(LinkChecker.Status.Broken, result.Status);
            Assert.Equal("HTTP 404", result.Reason);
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

    [Fact]
    public async Task CheckAsyncPropagatesCancellation()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "b.md"), "content");
            var markdownPath = Path.Combine(directory, "a.md");
            File.WriteAllText(markdownPath, "content");

            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var checker = new LinkChecker(directory);
            var link = new Link("./b.md", "text", 1, false);

            await Assert.ThrowsAsync<OperationCanceledException>(() =>
                checker.CheckAsync(link, markdownPath, cts.Token));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responseFactory;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
        {
            _responseFactory = responseFactory;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(_responseFactory(request));
        }
    }
}
