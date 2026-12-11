# RikerCommander 0.4.4 — iteration 19 screenshot-parity pass

Iteration 19 starts from the complete iteration 18 archive and audits the actual Total Commander 10.50 **Files**, **Mark**, **Commands**, **Net**, and **Show** screenshots supplied for the task. It preserves all existing behavior and adds the highest-priority selection/clipboard workflows requested by the user.

## Implemented

### Mark-menu selection files

- **Save Selection To File** writes selected absolute paths as UTF-8, one path per line.
- **Load Selection From File** uses a real open-file picker and accepts absolute paths, relative paths, quoted names, CRLF/LF input, and an optional UTF-8 BOM.
- Relative entries resolve against the active panel directory.
- Parent navigation is never persisted or restored, and loading selects only matching nodes currently visible in the panel.

### Mark-menu clipboard parity

The Mark menu now exposes all four screenshot workflows directly:

- selected names;
- names with full paths;
- names with visible details;
- full paths with visible details.

Detail output is tab-separated and follows the active panel's visible extension, size, date, and comment columns. The existing Files → Copy Names submenu remains available.

### Commands and Show surface fixes

- Added **Commands → Open Desktop Folder**, using the platform desktop location with a safe user-profile fallback.
- Added **Show → New Folder Tab**, reusing the existing tab model and `Ctrl+T` behavior.

### Tracking and tests

- Added `docs/TOTAL_COMMANDER_SCREENSHOT_GAP_TRACKER.md`, with every visible action from the five screenshots classified as implemented, partial, or missing.
- Added selection-list codec tests for deduplication, round-trip behavior, relative paths, and quoted entries.
- Main-menu coverage is now **128/128 command-bound leaves**, with no disabled or unbound leaf.

## Compatibility boundaries

This iteration does not claim full Total Commander parity. Important remaining differences include managed FTP panels, FTP download lists, PORT connections, separate search processes, a separate tree pane, vertical panel arrangement, selected-only view filtering, broad archive/encoding/checksum format parity, and dedicated UI in places where RikerCommander currently opens bounded reports.

## First compilation

The source targets .NET SDK 10.0.100:

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

The packaging environment does not contain a .NET SDK, C# compiler, or MSBuild. Static structural validation is performed before packaging; a successful compile is not claimed.
