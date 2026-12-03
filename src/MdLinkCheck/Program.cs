using MdLinkCheck;

namespace MdLinkCheck;

public static class Program
{
    private static readonly string[] MarkdownExtensions = { ".md", ".markdown", ".mdown", ".mkd" };

    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine("Usage: mdlinkcheck <file-or-directory>");
            return 2;
        }

        var root = args[0];
        if (!File.Exists(root) && !Directory.Exists(root))
        {
            Console.WriteLine($"Path not found: {root}");
            return 2;
        }

        var files = CollectMarkdownFiles(root);
        using var checker = new LinkChecker(Directory.GetCurrentDirectory());

        var brokenCount = 0;
        foreach (var file in files)
        {
            string text;
            try
            {
                text = await File.ReadAllTextAsync(file);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{file}: could not read ({ex.Message})");
                continue;
            }

            var links = MarkdownParser.ExtractLinks(text);
            foreach (var link in links)
            {
                var result = await checker.CheckAsync(link, file);
                if (result.Status == LinkChecker.Status.Broken)
                {
                    Console.WriteLine($"{file}:{link.Line} {link.Url} -> {result.Reason}");
                    brokenCount++;
                }
            }
        }

        Console.WriteLine($"Checked {files.Count} file(s). Broken links: {brokenCount}.");
        return brokenCount > 0 ? 1 : 0;
    }

    private static List<string> CollectMarkdownFiles(string root)
    {
        if (File.Exists(root))
        {
            return new List<string> { Path.GetFullPath(root) };
        }

        return Directory
            .EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(path => MarkdownExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            .Select(Path.GetFullPath)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();
    }
}
