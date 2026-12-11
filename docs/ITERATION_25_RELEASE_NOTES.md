# Riker Commander iteration 25 release notes

Version: **0.5.5**  
Baseline: **Riker Commander-V24-source.zip**

## Total Commander menu parity

### Files → Multi-Rename Tool

- Added deterministic preview ordering by original selection order, name, extension, or modified date.
- Added ascending/descending order control; counters are assigned after ordering, matching the visible preview.
- Added persistent named presets for every rule field, including patterns, replacement options, case conversion, counters, and order.
- Presets are stored in the user's RikerCommander configuration directory as bounded JSON and are committed through a temporary file before replacement.
- Added **Undo Last Rename** for the most recent successful batch.
- Undo uses the same two-phase sibling staging strategy as apply, so swaps, cycles, and case-only names remain safe.
- Undo validates that every renamed source still exists and refuses to overwrite an original name claimed after the rename.
- Failed undo staging/finalization is rolled back on a best-effort basis and reported instead of silently losing names.

### Show → Tree

- `Ctrl+F8` now uses the embedded recursive tree rather than the former numbered text report.
- The tree loads branches lazily, does not traverse reparse points, expands to the active path, and navigates the active panel.

## Regression coverage

- Preview ordering before counter assignment.
- Complete preset round-trip, case-insensitive replacement, persistent deletion, and unsafe-name rejection.
- Successful multi-file undo and refusal to overwrite an original path occupied after rename.

## Parity status

The 83 screenshot actions now classify as **66 implemented**, **17 partial**, and **0 missing**. Product-level gaps such as managed FTP/SFTP panels, synchronized editable content comparison, durable transfer queues, plugin-defined previews/columns, and native print dialogs remain explicitly partial.

## Compilation status

The source is prepared for the first restore/build/test run with .NET SDK 10.0.100. The packaging environment had no .NET SDK, MSBuild, or C# compiler, so these release notes do not claim a successful compilation.