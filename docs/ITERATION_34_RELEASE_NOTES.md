# Riker Commander iteration 34 release notes

Version: **0.6.4**  
Date: **2026-12-08**

## Scope

Iteration 34 upgrades **Show → Custom Columns Mode** from built-in fields only to an ordered, bounded provider-backed workflow. A custom panel layout can combine extension, size, date and comment with up to four portable content-provider columns.

## Content-column providers

- Added `content` entries to the existing plugin registry:
  - `content|column name|masks|absolute executable path`
  - masks support `*`, `?`, and semicolon-separated alternatives;
  - each provider contributes one named custom column.
- The Custom Columns menu accepts `content:<name>` tokens and preserves their order.
- Up to four provider fields are shown beside the existing built-in columns.
- Provider values load asynchronously for matching files; directories and non-matching files remain blank.
- Provider output is normalized to one trimmed UTF-8 line.

The **Configuration → Plugins** template now documents `viewer`, `thumbnail`, and `content` contracts. Windows-only Total Commander WDX binaries are not loaded; executable providers are the portable cross-platform equivalent.

## Safety and responsiveness

- Starts executables directly, never through a command shell.
- Passes the canonical selected file path as exactly one argument.
- Cancels stale work when the panel changes directory or leaves the custom mode.
- Limits each provider to 5 seconds, 4 KiB of value output and 8 KiB of diagnostics.
- Limits concurrent provider executions to four per panel.
- Missing, failed, timed-out and oversized providers leave a blank cell without breaking panel navigation.

## Metadata-aware cache

- Added a thread-safe least-recently-used cache limited to 512 values.
- Keys include provider name and executable, canonical source path, file length and UTC modification time.
- Changed files cannot reuse stale values; switching modes or returning to a directory can reuse unchanged values.

## Regression coverage

Four tests cover:

- ordered content-provider parsing, duplicate/invalid-row rejection and Total Commander-style masks;
- ordered provider selection and the four-column limit;
- one-argument, no-shell process construction and provider environment;
- cache eviction and source-metadata invalidation.

## Feature tracking

| Status | Iteration 33 | Iteration 34 |
|---|---:|---:|
| Implemented screenshot actions | 76 | **77** |
| Partial screenshot actions | 7 | **6** |
| Missing screenshot actions | 0 | **0** |
| Main-menu command-bound leaves | 138/138 | **138/138** |

The six remaining partial screenshot actions are the managed FTP/FTPS/SFTP panel family, authenticated list download, and obsolete physical PORT-cable transport.

## First compilation

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Target: .NET SDK 10.0.100 / `net10.0`.
