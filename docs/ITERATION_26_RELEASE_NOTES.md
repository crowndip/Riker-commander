# Riker Commander iteration 26 release notes

Version: **0.5.6**  
Baseline: **Riker Commander-V25-source.zip**

## Total Commander menu parity

### Files → Compare By Content

- Replaced the report-only workflow with a dedicated aligned two-column comparison dialog.
- Recognizes nearby inserted and removed lines without cascading every following line into a difference.
- Adds previous/next difference navigation and per-row left-to-right or right-to-left transfer.
- Text rows are editable and either side can be saved independently.
- Saves retain the source BOM encoding and newline convention, write to a sibling staging file, flush, and atomically replace the destination.
- Files are bounded to 8 MiB per side in the editable comparer.
- Invalid text opens as bounded, read-only hexadecimal rows rather than being silently decoded or rewritten.

### Commands → Synchronize Dirs

- Replaced the prompt/report flow with a dedicated preview grid.
- Supports preview, left-to-right, right-to-left and newer-wins planning.
- Adds semicolon-separated include/exclude masks and configurable timestamp tolerance.
- Every action is individually selectable before execution.
- Equal files, conflicts, one-sided files, copy direction and deletion direction are visible in the grid.
- Optional deletion propagation is disabled by default and applies only to directional modes.
- Recursive scanning skips reparse points and tolerates inaccessible/disappearing subtrees.
- Copies stage beside the destination, validate staged length, retain timestamps and atomically commit.
- Deletes first move the file to a unique sibling staging name and restore it if final deletion fails.

### Commands → CD Tree

- `Alt+F10` now opens the same embedded recursive lazy tree used by Show → Tree.
- The tree follows the active directory, expands only visited branches and avoids reparse points.

## Regression coverage

- Four content-alignment tests cover inserted lines, removed lines, editable row transfer and independent-side reconstruction.
- Three synchronization-planner tests cover directional copy/deletion actions, include/exclude masks, timestamp tolerance and newer-wins conflicts.

## Parity status

The 83 screenshot actions now classify as **69 implemented**, **14 partial**, and **0 missing**. Remaining partial areas are principally managed FTP/FTPS/SFTP panels and credentials, native printer selection/layout, visual internal-association editing, durable transfer queues, plugin-defined columns/previews, broader thumbnail formats, custom-view rule automation and the obsolete physical PORT transport.

## Compilation status

The source is prepared for the first restore/build/test run with .NET SDK 10.0.100. The packaging environment has no .NET SDK, MSBuild, or C# compiler, so these release notes do not claim a successful compilation.
