# mdlinkcheck

A small command-line tool that scans Markdown files for broken links. It checks both HTTP(S) links (via HEAD, falling back to GET) and relative file references, and reports each broken link with its file and line number.

## Features

- Recursively scans a directory or checks a single file.
- Extracts inline links, images, and reference-style links.
- Validates relative paths against the Markdown file's location.
- Skips anchors, mailto, and data URIs.
- Ignores links in fenced code blocks, indented code blocks, inline code, and HTML comments.
- Returns a non-zero exit code when broken links are found.

## Requirements

- .NET SDK 8.0 or later.

## Build

```bash
dotnet build src/MdLinkCheck/MdLinkCheck.csproj
```

## Test

```bash
dotnet test tests/MdLinkCheck.Tests/MdLinkCheck.Tests.csproj
```

## Usage

```bash
dotnet run --project src/MdLinkCheck/MdLinkCheck.csproj -- ./docs
```

Set a custom HTTP timeout in seconds:

```bash
dotnet run --project src/MdLinkCheck/MdLinkCheck.csproj -- ./docs --timeout 30
```

Example output:

```
docs/guide.md:12 https://example.com/missing -> HTTP 404
docs/guide.md:18 ./images/diagram.png -> file not found
Checked 3 file(s). Broken links: 2.
```

## License

MIT
