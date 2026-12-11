# Riker Commander iteration 10 release notes

## Complete cumulative source

This directory is the complete project, not a patch. It contains the solution,
all source and test projects, Avalonia resources, assets, central package
configuration, workflows, packaging scripts, prior hardening work, and the
iteration 10 changes.

The application and bundle version is **0.3.5**.

## New: read-only internal file viewer

Select exactly one file and press **F3**, or choose **View file (F3)** from the
file-list context menu.

The viewer provides:

- text and fixed-width hexadecimal modes;
- bounded 64 KiB page reads instead of loading an entire large file;
- previous/next page navigation;
- UTF-8, UTF-16, UTF-16BE, and UTF-32 selection;
- automatic UTF BOM detection;
- a warning when the loaded bytes appear binary;
- page-local, ordinal find-next with optional case matching;
- cancellable reads and read-only content controls.

The service enforces a 1 MiB maximum page request even if a future caller uses
a larger page than the UI. It requires a readable, seekable stream and never
opens the selected file for writing.

## Regression coverage

`FileViewerServiceTests` covers:

- exact byte-window paging and navigation flags;
- UTF-8 BOM detection and removal;
- binary-content detection;
- deterministic hex offsets and output;
- rejection of unbounded page sizes;
- pre-cancelled reads;
- case-sensitive/case-insensitive search and match-count caps.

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

## Known limitations

- Search is limited to the loaded page; it does not yet scan the complete file.
- A multi-byte character split exactly at a page boundary can display a
  replacement character on one of the two pages.
- Encoding detection is BOM-based; files without a BOM default to UTF-8.
- Image/general-purpose preview and direct byte-offset jumping remain planned.
- Full desktop UI behavior still requires Windows and Linux end-to-end
  verification in a graphical environment.
