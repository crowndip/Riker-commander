# RikerCommander 0.4.2 — iteration 17 menu semantics and filesystem analysis

Iteration 17 starts from the complete iteration 16 archive. It preserves the
121/121 main-menu binding coverage and corrects menu entries that previously
shared a generic command even though Total Commander gives them distinct behavior.

## Implemented

### Occupied-space commands

- **Calculate occupied space (Ctrl+L)** now scans the selected files/directories,
  or the current node when no explicit selection exists.
- **Show occupied space (Shift+Alt+Enter)** scans the visible entries in the active
  panel and produces a per-entry and total report.
- The scanner is bounded to 1,000,000 entries per root, does not traverse symbolic
  links/reparse points, tolerates inaccessible entries, reports skipped entries,
  prevents byte-counter overflow, and runs away from the UI thread.
- `Alt+D` now focuses the directory selector, preserving direct path entry after
  `Ctrl+L` was aligned with Total Commander behavior.

### Navigable directory tree

- **Directory tree (Alt+F10)** and **Tree (Ctrl+F8)** now build an indexed,
  alphabetic, depth-first directory tree instead of only generating a passive report.
- After reviewing the tree, the user can enter an index and navigate the active panel
  to that directory.
- Tree enumeration is bounded to 20,000 directories, does not follow links/reparse
  points, and reports inaccessible and truncated branches.

### Keyboard-shortcut help

- **Keyboard shortcuts** now has its own command instead of opening the same README as
  **Help**.
- The generated report lists the Total Commander-style key bindings and points to the
  startup-loaded `hotkeys.txt` customization file.

## Tests and tracking

- Added `FileSystemAnalysisTests` for recursive size totals, single-file size,
  bounded scans, indexed tree order and tree truncation.
- Updated `docs/MENU_FEATURE_TRACKER.md`,
  `docs/FEATURE_GAPS_AND_IMPLEMENTATION.md`, and `VALIDATION_REPORT.md`.

## Coverage

| Menu status | Result |
|---|---:|
| Main-menu leaves | 121 |
| Command-bound | 121 |
| Disabled/no-op | 0 |
| Enabled leaves missing commands | 0 |

## Compatibility boundaries

This source does not claim binary identity with proprietary Total Commander
subsystems. FTP remains an external-client handoff, Quick View still uses the
viewer dialog rather than the opposite panel, tree selection is report-and-index
based rather than an embedded expandable control, and advanced configuration is
file-based rather than a drag-and-drop designer.

## First compilation

The source targets .NET SDK 10.0.100:

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

The packaging environment does not contain a .NET SDK, so this iteration is
statically validated and prepared for first compilation; a successful compile is
not claimed.
