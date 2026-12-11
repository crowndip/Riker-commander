# RikerCommander 0.5.4 — iteration 24 archive menu parity

Iteration 24 starts from the complete Riker Commander V23 source archive and upgrades two Files-menu workflows to direct Total Commander-style behavior.

## Unpack Specific Files

- RikerCommander now lists archive entries without extracting them first.
- A dedicated dialog displays each stored path, type, expanded size, compressed size, and extraction checkbox.
- Users can select all, select none, or select/unselect entries using semicolon-separated `*` and `?` masks.
- The selected destination comes from the native folder picker.
- Only selected entries enter the existing background operation pipeline.
- Selective extraction retains the existing protections: absolute/traversal/link rejection, no overwrite, entry and byte quotas, sibling staging files, cancellation, progress, and rollback.
- Unknown or stale selected entry names fail the operation and roll back files already created by that extraction.

## Test Archive(s)

- The previous ZIP-only implementation has been replaced with the archive provider used by normal extraction.
- Every non-directory payload is streamed through the format decoder so CRC/integrity errors exposed by the provider are detected.
- The test applies the same path/link policy and entry/expanded-byte limits as extraction without writing output files.
- ZIP, 7z, TAR and the supported GZip/BZip2/XZ/LZip families now use the same command.
- The report includes entry count, file count and expanded bytes for each selected archive.

## Tests and status

- Added tests for entry listing without extraction, selected-only extraction, stale-selection rollback, full-stream result totals, and wildcard selection in the dialog.
- Screenshot tracker: **83/83 rows classified**, with **64 Implemented**, **19 Partial**, and **0 Missing**.
- Main menu: **138/138 leaves command-bound**, with **0 disabled/no-op leaves**.
- The source targets .NET SDK 10.0.100. Static validation was performed in the processing environment; a successful compilation is not claimed when no .NET SDK/compiler is installed.