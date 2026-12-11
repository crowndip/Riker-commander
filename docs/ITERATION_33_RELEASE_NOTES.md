# Riker Commander iteration 33 release notes

Version: **0.6.3**  
Date: **2026-12-08**

## Scope

Iteration 33 upgrades **Show → Thumbnail View** from local-image-only decoding to a bounded, provider-backed and cached workflow. The menu action now supports generated thumbnails for PDF, video, document and organization-specific formats while preserving the existing local-image path and normal-icon fallback.

## Thumbnail providers

- Added ordered `thumbnail` entries to the existing plugin registry:
  - `thumbnail|name|masks|absolute executable path`
  - masks support `*`, `?`, and semicolon-separated alternatives;
  - the first matching enabled provider is used.
- Starts the executable directly, never through a command shell.
- Passes the selected file path as exactly one argument.
- Advertises a 256×256 image request through environment variables and accepts one encoded image on standard output.
- Enforces a 15-second execution limit, an 8 MiB image limit and a 64 KiB diagnostic limit.
- Cancels stale provider work when thumbnail mode closes.
- Rejects relative executable paths and ignores malformed or disabled registry rows.
- Missing, failed, timed-out, oversized, empty and invalid-image providers safely fall back to the normal file icon.

The **Configuration → Plugins** command now creates/opens a registry template containing both `viewer` and `thumbnail` contracts. Windows-only Total Commander plugin binaries are not loaded; executable providers are the portable cross-platform equivalent.

## Bounded cache

- Added a thread-safe least-recently-used cache for encoded provider output.
- The cache is limited to 128 entries and 64 MiB.
- Keys include the canonical source path, file length and UTC modification time, so changed files do not reuse stale thumbnails.
- Cache reads return immutable copies; decoded Avalonia bitmaps remain owned by their row and are disposed when thumbnail mode closes.

## Regression coverage

Four tests cover:

- ordered thumbnail-provider parsing and invalid-row rejection;
- one-argument, no-shell process construction and provider environment;
- LRU eviction plus immutable cache reads;
- source-metadata invalidation.

## Feature tracking

| Status | Iteration 32 | Iteration 33 |
|---|---:|---:|
| Implemented screenshot actions | 75 | **76** |
| Partial screenshot actions | 8 | **7** |
| Missing screenshot actions | 0 | **0** |
| Main-menu command-bound leaves | 138/138 | **138/138** |

The seven remaining partial screenshot actions are the managed FTP/FTPS/SFTP panel family, authenticated list download, legacy physical PORT transport and provider-defined custom columns.

## First compilation

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Target: .NET SDK 10.0.100 / `net10.0`.