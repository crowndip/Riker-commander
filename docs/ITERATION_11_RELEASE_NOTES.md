# Riker Commander iteration 11 release notes

## Complete cumulative source

This directory is the complete project, not a patch. It contains the solution,
all source and test projects, Avalonia resources, assets, central package
configuration, workflows, packaging scripts, every prior hardening change, and
the iteration 11 changes.

The application and bundle version is **0.3.6**.

## Improved internal viewer

Select exactly one file and press **F3**, or choose **View file (F3)** from the
file-list context menu.

### Full-file find-next

The viewer's find command now scans the complete file instead of only the loaded
page. The implementation:

- reads bounded windows and never loads the complete file into memory;
- overlaps adjacent windows so a match split at a page boundary is found;
- supports ordinal case-sensitive and case-insensitive matching;
- continues from the previous match and wraps to the start of the file;
- reports the matching byte position and selects the match in the displayed page;
- checks cancellation before and during every window read;
- limits search text to 4,096 characters and keeps the existing 1 MiB maximum
  page request.

Full-file text search is available in Text mode. Hexadecimal byte-pattern search
is still planned.

### Safer text paging and encoding detection

Sequential text pages now stop before an incomplete UTF-8, UTF-16, or UTF-32
character and continue at that exact byte on the next page. This removes the
replacement-character artifact previously documented for valid files whose
characters happened to cross a 64 KiB boundary.

Automatic detection continues to prioritize BOMs and now conservatively infers
BOMless UTF-16LE, UTF-16BE, UTF-32LE, and UTF-32BE from repeated zero-byte
patterns. Binary warnings are based on decoded text in Text mode, so ordinary
UTF-16/UTF-32 files are not marked binary just because their encoded bytes
contain zeroes.

## Regression coverage

`FileViewerServiceTests` now also covers:

- a UTF-8 multi-byte character split by a requested page boundary;
- BOMless UTF-16LE inference and binary classification;
- a search term split across two bounded read windows;
- case-insensitive wrap-around search;
- cancellation before full-file searching begins.

Existing paging, BOM, binary detection, hex formatting, validation, and
page-local search tests remain in the cumulative suite.

## Build, test, and run

Install the .NET 10 SDK. From the project root:

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --no-restore --configuration Release
dotnet test RikerCommander.sln --no-build --configuration Release
dotnet run --project src/RikerCommander/RikerCommander.csproj --framework net10.0
```

For a faster application-only build:

```bash
dotnet restore src/RikerCommander/RikerCommander.csproj
dotnet build src/RikerCommander/RikerCommander.csproj --no-restore --configuration Release --framework net10.0
dotnet run --project src/RikerCommander/RikerCommander.csproj --no-build --configuration Release --framework net10.0
```

See `docs/INSTALL.md` for platform prerequisites and publishing commands.

## Verification status

The complete source tree passed ZIP/source inventory, solution and project-reference,
XML/XAML/resource, version, and delimiter-balance checks. The current execution
container has no .NET SDK, and both official SDK download endpoints returned HTTP
403, so compilation and automated test execution could not be performed here.
The commands above are the required verification sequence on a machine with the
.NET 10 SDK.

## Known limitations

- Hexadecimal byte-pattern search is not yet implemented.
- Automatic BOMless Unicode detection is intentionally conservative; ambiguous
  files still default to UTF-8 and can be changed with the encoding selector.
- Direct byte/percentage jumping, image preview, and legacy code pages remain
  planned.
- Runtime messages added by the fork still need migration into localized
  resources.
- Full desktop behavior still requires Windows and Linux end-to-end verification
  in a graphical environment.
