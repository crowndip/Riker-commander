# Riker Commander / RikerCommander iteration 5

This archive is the complete cumulative source tree. It is not a patch: it
contains the solution, every production and test project, Avalonia resources,
assets, packaging scripts, workflows, documentation, and all prior hardening
changes present in the December 7 baseline.

## User-facing feature: Total Commander-style multi-rename

1. Select one or more files or directories in the active panel.
2. Press **Ctrl+M** on Windows/Linux or **Meta+M** on macOS. The command is also
   available in the file-list context menu.
3. Edit the name pattern, extension pattern, search/replace options, case mode,
   or counter settings.
4. Review the live old-name/new-name/error table.
5. Apply is enabled only when at least one name changes and every row is valid.

Supported placeholders:

- `[N]` — current base name; slices such as `[N1-3]` are supported.
- `[E]` — extension without the dot.
- `[P]` — parent directory name.
- `[C]` — configurable counter.
- `[Y]`, `[M]`, `[D]` — modification year, month, and day.
- `[h]`, `[m]`, `[s]` — modification hour, minute, and second.

The operation uses unique sibling staging names, supports swaps and longer rename
cycles, and performs best-effort rollback when staging or finalization fails.
Immediately before staging it repeats destination collision checks, so a new file
created while the preview is open blocks the rename instead of being used as a
destination.

## Source changes

- Added `MultiRenameDialog`, its ViewModel, navigation parameter, and result.
- Connected active-panel selections to the existing `IMultiRenameService`.
- Added Ctrl/Meta+M keyboard routing and a context-menu command.
- Added live preview and validation UI.
- Extended the file-node ViewModel contract with the full name and modification
  timestamp needed by rename patterns.
- Added pre-apply collision revalidation and a stale-preview regression test.
- Updated the feature-gap tracker and English resource catalog.

## Build and run

### Prerequisites

- .NET 10 SDK.
- Linux desktop packages required by Avalonia for your distribution.

From the repository root:

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --no-restore --configuration Release
dotnet test RikerCommander.sln --no-build --configuration Release
dotnet run --project src/RikerCommander/RikerCommander.csproj --framework net10.0
```

For a compatibility build targeting .NET 8:

```bash
dotnet publish src/RikerCommander/RikerCommander.csproj \
  --configuration Release \
  --framework net8.0 \
  --self-contained false
```

Platform packaging helpers are under `scripts/`; installation details are in
`docs/INSTALL.md`.

## Verification status in this delivery environment

Project/resource/Avalonia XML parsed successfully, ZIP integrity was checked,
and the source change set was reviewed for whitespace and structural errors.
Compilation and test execution could not be run in the delivery container
because it has no .NET SDK and all official SDK download endpoints returned HTTP
403. The code therefore remains **implemented, not platform-verified**, in the
feature tracker. Run the commands above on Windows and Linux before using the
batch rename on important data.

## Next priorities

1. Run and fix the complete solution/test suite on Windows and Linux.
2. Add multi-rename presets, per-row inclusion, and an undo journal.
3. Complete explicit archive extraction containment, quotas, cancellation, and
   hostile-archive regression coverage.
4. Add byte-level operation progress and durable recovery for staged writes.
