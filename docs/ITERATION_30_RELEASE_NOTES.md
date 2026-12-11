# Riker Commander iteration 30 release notes

Version: **0.6.0**  
Date: **2026-12-08**

## Scope

Iteration 30 completes the full product rebranding to **Riker Commander** while retaining the Total Commander-style menu structure and behavior delivered through iteration 29.

## Completed rebranding

- Renamed the solution to `RikerCommander.sln`.
- Renamed all source/test projects, directories, namespaces, XAML classes, imports, assembly references and project references to `RikerCommander.*`.
- Renamed the primary output to `riker-commander` and updated Windows, Linux and macOS publishing workflows.
- Updated Linux desktop metadata and macOS bundle name/display name/identifier.
- Rebranded the main window, About dialog, all localized About values, logs, data store, configuration folders, temporary-file prefixes and generated configuration templates.
- Added original two-panel RC application artwork in PNG, ICO and ICNS formats.
- Added `NOTICE.md` so the Camelot upstream remains clearly and legally attributed while the active product identity is Riker Commander.

## Total Commander visual alignment

- Replaced all 148 literal Czech main-menu headers with English labels aligned to the supplied Total Commander screenshots.
- Preserved the existing 138 executable menu leaves, stable command IDs, dispatcher cases and shortcut bindings.
- Selected the existing light theme as the default, matching the supplied classic light menu/panel presentation more closely.
- Kept a distinct Riker Commander icon and product identity; no Total Commander logo or protected product branding was copied.

## Feature tracking

| Status | Iteration 29 | Iteration 30 |
|---|---:|---:|
| Implemented screenshot actions | 73 | **73** |
| Partial screenshot actions | 10 | **10** |
| Missing screenshot actions | 0 | **0** |
| Main-menu command-bound leaves | 138/138 | **138/138** |
| Literal main-menu labels aligned to English reference | 0/148 | **148/148** |

The ten partial screenshot actions remain managed FTP/FTPS/SFTP panels and credential handling, complete network-connection management on every OS, legacy physical PORT transport, plugin-defined columns, richer thumbnails, and additional Quick View providers.

## Compatibility note

Because the solution/project/namespace and persistent-storage identities changed, this is a source-level breaking rename for downstream code that imports `Camelot.*`. Existing application data is intentionally stored under the new Riker Commander identity rather than silently mixing old and new product state.

## First compilation

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Target: .NET SDK 10.0.100 / `net10.0`.
