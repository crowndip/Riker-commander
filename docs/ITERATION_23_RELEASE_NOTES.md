# RikerCommander 0.5.3 — iteration 23 menu parity pass

Iteration 23 starts from the complete Riker Commander V22 source archive and closes three additional Total Commander screenshot behavior gaps while adding the missing Background Transfer Manager command surface.

## Show menu

- **Separate Tree** is now a persistent recursive directory tree rooted at the active volume.
- Branches are enumerated only when expanded, filesystem reparse points are not followed, and inaccessible or disappearing directories fail closed.
- The active directory path expands automatically and selecting a tree node navigates the active panel.
- **Programs** now recognizes `.exe`, `.com`, `.bat`, `.cmd`, `.msi`, and `.ps1` on Windows, and native execute permission bits on Unix-like platforms. Directories remain visible for navigation.

## Files menu

- **Calculate Occupied Space** retains its bounded, link-safe report and now writes calculated directory sizes into the active panel's Size column.
- Calculated directories participate in size sorting; uncalculated directories keep the normal `<DIR>` representation.

## Commands menu

- Added **Background Transfer Manager** directly to Commands, matching the supplied menu reference.
- The manager is a dedicated live panel with active and finished operation sections.
- Existing per-operation progress and cancellation commands are reused rather than duplicating the operation engine.
- Durable restart-persistent queues and pause/resume controls remain explicitly tracked as a partial product-level difference.

## Tests and status

- Added recursive-tree lazy loading, active-path expansion, and navigation tests.
- Added directory-size display coverage and transfer-manager toggle coverage.
- Screenshot tracker: **83/83 rows classified**, with **62 Implemented**, **21 Partial**, and **0 Missing**.
- Main menu: **138/138 leaves command-bound**, with **0 disabled/no-op leaves**.
- Stable command identifiers: **127/127 handled**.
- The source targets .NET SDK 10.0.100. Static validation was performed in the processing environment; a successful compilation is not claimed because no .NET SDK/compiler is installed there.
