using System.Net;
using System.Net.Http;

namespace MdLinkCheck;

public sealed class LinkChecker : IDisposable
{
    public enum Status { Ok, Broken, Skipped }

    public sealed record Result(Link Link, string FilePath, Status Status, string Reason);

    private readonly string _baseDirectory;
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;

    public LinkChecker(string baseDirectory, TimeSpan? timeout = null)
    {
        _baseDirectory = Path.GetFullPath(baseDirectory);
        _http = new HttpClient { Timeout = timeout ?? TimeSpan.FromSeconds(15) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("mdlinkcheck/1.0");
        _ownsHttpClient = true;
    }

    public LinkChecker(string baseDirectory, HttpClient httpClient)
    {
        if (httpClient is null)
        {
            throw new ArgumentNullException(nameof(httpClient));
        }

        _baseDirectory = Path.GetFullPath(baseDirectory);
        _http = httpClient;
        _ownsHttpClient = false;
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _http.Dispose();
        }
    }

    public static bool IsHttp(string url) =>
        url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    public static bool IsMailto(string url) =>
        url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);

    public static bool IsData(string url) =>
        url.StartsWith("data:", StringComparison.OrdinalIgnoreCase);

    public async Task<Result> CheckAsync(Link link, string filePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var url = link.Url;
        if (string.IsNullOrWhiteSpace(url))
        {
            return new Result(link, filePath, Status.Broken, "empty url");
        }

        if (url.StartsWith("#", StringComparison.Ordinal))
        {
            return new Result(link, filePath, Status.Skipped, "anchor");
        }

        if (IsMailto(url) || IsData(url))
        {
            return new Result(link, filePath, Status.Skipped, "non-http scheme");
        }

        if (IsHttp(url))
        {
            return await CheckHttpAsync(link, filePath, url, cancellationToken);
        }

        return CheckRelative(link, filePath, url, cancellationToken);
    }

    private async Task<Result> CheckHttpAsync(Link link, string filePath, string url, CancellationToken cancellationToken)
    {
        var requestUrl = url;
        var fragmentIndex = requestUrl.IndexOf('#');
        if (fragmentIndex >= 0)
        {
            requestUrl = requestUrl.Substring(0, fragmentIndex);
        }

        if (string.IsNullOrWhiteSpace(requestUrl))
        {
            return new Result(link, filePath, Status.Skipped, "anchor");
        }

        // Some servers reject HEAD or fail while handling it. A successful HEAD is
        // enough, but otherwise retry with GET before reporting the link broken.
        try
        {
            using var head = new HttpRequestMessage(HttpMethod.Head, requestUrl);
            using var headResponse = await _http.SendAsync(head, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if ((int)headResponse.StatusCode < 400)
            {
                return new Result(link, filePath, Status.Ok, string.Empty);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Fall through to the GET attempt.
        }

        try
        {
            using var get = new HttpRequestMessage(HttpMethod.Get, requestUrl);
            using var getResponse = await _http.SendAsync(get, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if ((int)getResponse.StatusCode < 400)
            {
                return new Result(link, filePath, Status.Ok, string.Empty);
            }

            return new Result(link, filePath, Status.Broken, $"HTTP {(int)getResponse.StatusCode}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new Result(link, filePath, Status.Broken, ex.Message);
        }
    }

    private Result CheckRelative(Link link, string filePath, string url, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var pathPart = url.Split('?')[0].Split('#')[0];
        if (string.IsNullOrWhiteSpace(pathPart))
        {
            return new Result(link, filePath, Status.Skipped, "anchor");
        }

        try
        {
            pathPart = Uri.UnescapeDataString(pathPart);
        }
        catch (UriFormatException)
        {
            // Keep the original path when it is not valid percent-encoding.
        }
        catch (ArgumentException)
        {
            // Keep the original path when it is not valid percent-encoding.
        }

        string candidate;
        try
        {
            if (Path.IsPathRooted(pathPart))
            {
                candidate = pathPart;
            }
            else
            {
                var directory = string.IsNullOrEmpty(filePath) ? null : Path.GetDirectoryName(filePath);
                if (string.IsNullOrEmpty(directory))
                {
                    directory = _baseDirectory;
                }
                else if (!Path.IsPathRooted(directory))
                {
                    directory = Path.Combine(_baseDirectory, directory);
                }
                candidate = Path.Combine(directory, pathPart);
            }
        }
        catch (Exception)
        {
            return new Result(link, filePath, Status.Broken, "invalid path");
        }

        try
        {
            candidate = Path.GetFullPath(candidate);
        }
        catch
        {
            return new Result(link, filePath, Status.Broken, "invalid path");
        }

        bool exists;
        try
        {
            exists = File.Exists(candidate) || Directory.Exists(candidate);
        }
        catch
        {
            exists = false;
        }

        if (exists)
        {
            return new Result(link, filePath, Status.Ok, string.Empty);
        }

        return new Result(link, filePath, Status.Broken, "file not found");
    }
}
