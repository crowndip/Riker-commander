# Main-menu implementation tracker

This tracker records implementation history and command wiring for the Total Commander-style main menu.
A leaf is **command-bound** only when it resolves to an executable application
command. Product-parity notes distinguish a working Riker Commander implementation from
features that still rely on a narrower cross-platform substitute.

For the current source-level compatibility assessment of all 138 menu actions, see
[TOTAL_COMMANDER_COMPATIBILITY_TRACKER.md](TOTAL_COMMANDER_COMPATIBILITY_TRACKER.md).
Command-bound or historically implemented does not mean fully Total Commander-compatible.

## Current coverage (iteration 37)

| Menu | Leaf actions | Command-bound | Disabled/no-op | Notes |
|---|---:|---:|---:|---|
| Files | 49 | 49 | 0 | File, archive, checksum, compare, synchronization, print, clipboard, visual internal-association management and bounded occupied-space workflows are connected. |
| Mark | 16 | 16 | 0 | Group, all/none/invert, extension, in-memory and file-backed selection, directory comparison, and all screenshot clipboard variants are connected. |
| Commands | 18 | 18 | 0 | Navigation, reports, panel, terminal, tree via Show, persisted directory hotlist, desktop, comments, synchronization preview/execution, separate-process search and the live background transfer manager are connected. |
| Net | 13 | 13 | 0 | Integrated network connection inventory/connect/disconnect/browse, visual FTP profile management, a managed FTP/FTPS/SFTP remote browser and list downloads, pinned SFTP host-key verification, platform network-drive/share integration and the PORT network-path replacement are connected. |
| Show | 23 | 23 | 0 | Brief/full/comments/large-icon/custom modes, provider-defined custom columns, opposite-panel Quick View, separate tree, panel orientation, folder-tab creation, dedicated `*v5*`, filters, sorting and refresh are connected. |
| Configuration | 10 | 10 | 0 | Settings plus registry-file editors and atomic session-state saving are connected. Internal Associations is located in Files to match the reference menu. |
| Start | 3 | 3 | 0 | Named user commands and the persistent Start registry are connected. |
| Help | 5 | 5 | 0 | Help, generated shortcut reference, About, license and website actions are connected. |
| **Total** | **137** | **137** | **0** | **Every visible main-menu leaf has an executable command.** |

The original menu had 120 leaf actions. Directory history is represented as
separate **Back** and **Forward** actions. Iteration 19 added seven screenshot-
driven leaves and iteration 20 added the seven remaining screenshot-gap commands,
resulting in 135 leaves.

Iteration 22 adds dedicated **Directory Hotlist** and `*v5*` preset leaves,
resulting in 137 leaves.

Iteration 23 adds the screenshot's dedicated **Background Transfer Manager** leaf,
resulting in 138 leaves.

Iteration 24 does not add menu leaves. It upgrades the existing **Unpack Specific
Files** and **Test Archive(s)** leaves from partial substitutes to integrated,
format-aware workflows.

Iteration 25 also keeps 138 leaves. It completes the screenshot-level **Multi-Rename
Tool** workflow with ordering, persistent presets and last-batch undo, and routes
**Show → Tree** to the embedded lazy tree.

Iteration 26 keeps all 138 leaves command-bound and upgrades **Compare By Content**,
**Synchronize Dirs**, and **CD Tree** from partial substitutes to integrated dialogs.

Iteration 27 keeps all 138 leaves command-bound and upgrades **Internal Associations**
and **Custom View Modes** from text/prompt configuration to integrated visual editors.

Iteration 28 keeps all 138 leaves command-bound and upgrades all three **Files → Print**
actions from report/file opening to an integrated preview and native queue workflow.

Iteration 29 keeps all 138 leaves command-bound and upgrades **Commands → Background
Transfer Manager** with a durable serial copy/move queue, crash-safe restore, pause/resume,
cancellation and queue ordering.


Iteration 30 keeps all 138 leaves command-bound and completes the product-identity pass: every menu label is now presented in English using the supplied Total Commander reference wording, while the existing command IDs and dispatcher behavior remain unchanged.

## Iteration 30 Riker Commander rebranding pass

| Area | Iteration 30 implementation | Verification note |
|---|---|---|
| Product identity | Renamed the solution, all 33 buildable projects, namespaces, project references, executable, desktop entry, bundle metadata, storage names and deployment paths to Riker Commander identities. | Old Camelot identifiers remain only in the explicit upstream-attribution URL and notice. |
| Main menu | Replaced 148 hard-coded Czech literal menu headers with English labels aligned to the supplied Total Commander menus. | All 138 leaves retain their original command bindings and command IDs. |
| Visual brand | Added a distinct RC twin-panel icon in PNG, ICO and ICNS formats; changed the title/About surfaces to “Riker Commander”; selected the light theme by default. | The icon is original artwork and the light palette preserves the familiar classic commander layout without copying Total Commander branding. |
| Packaging | Updated Linux desktop metadata, Windows/Linux/macOS publishing paths and archive names for the `riker-commander` executable. | The missing legacy WiX project reference was removed from the solution so the first solution build has no dangling project. |

## Iteration 29 durable-transfer parity pass

| Area | Iteration 29 implementation | Parity note |
|---|---|---|
| Durable queue | Copy and move descriptors are atomically committed before execution and removed only after completion or cancellation. Interrupted jobs are restored paused on the next start. | Restoring paused avoids an unattended destructive move retry after a crash. |
| Pause and resume | Queued jobs pause immediately. Active jobs cancel the current transactionally staged file, retain the durable descriptor, and rebuild only unfinished work when resumed. | Pause happens at a safe file boundary rather than preserving a partially written destination. |
| Queue management | Transfers run serially and expose per-job pause/resume, cancellation and up/down ordering in the manager. | The active job cannot be reordered; queued jobs can. |
| Resume safety | Existing destinations are treated as completed only when size and modification time match; missing or ambiguous work is retried or reported rather than silently discarded. | Full content verification remains the responsibility of the copy operation, which hashes staged content before commit. |

## Iteration 28 native-print parity pass

| Area | Iteration 28 implementation | Parity note |
|---|---|---|
| File printing | Dedicated preview, native queue discovery and selected-printer submission through the registered application. | Windows uses the application's `Print`/`PrintTo` shell verb and the selected driver's layout. |
| Directory printing | Current-directory and recursive listings are formatted with timestamps, sizes and relative names, capped at 100,000 entries and do not recurse through reparse points. | The complete document is spooled; the on-screen preview is bounded to keep the dialog responsive. |
| Portable job options | Copies, page size and orientation are explicit controls; CUPS receives them as isolated `lp` arguments. | Windows printer-driver defaults govern paper/orientation because the portable shell verb exposes no safe common job-ticket API. |
| Process safety | Printer names and paths remain discrete process arguments; PowerShell single-quoted literals are escaped. | No user value is passed through `cmd`, `/bin/sh` or an interpolated shell command. |

## Iteration 27 association/view-mode parity pass

| Area | Iteration 27 implementation | Parity note |
|---|---|---|
| Internal associations | Ordered visual wildcard/application rules, add/remove/reorder, native executable picker, duplicate-mask validation and atomic text persistence. | Keeps the portable `wildcard|executable` format; the first match wins exactly as shown by the editor order. |
| Custom view modes | Visual named layouts with extension/size/date/comment toggles, ordered directory masks, native folder picker, manual apply and automatic switching on both panels after navigation. | Keeps backward compatibility with the prior `name|columns` rows by treating them as manual-only modes. |

## Iteration 26 compare/synchronize/tree parity pass

| Area | Iteration 26 implementation | Parity note |
|---|---|---|
| Compare by content | Dedicated aligned two-column grid with insertion/removal recognition, previous/next difference navigation, editable text rows, left↔right row transfer, atomic save, and bounded hexadecimal binary comparison. | Text comparison is bounded to 8 MiB per file; larger files retain the separate paged viewer workflow. |
| Synchronize dirs | Dedicated preview grid with selectable actions, directional/newer-wins modes, masks, timestamp tolerance, conflict reporting, optional deletion propagation, link-safe scanning, staged copies, and rollback-aware deletions. | Restart-persistent synchronization jobs are outside the screenshot command and remain a transfer-manager enhancement. |
| CD Tree | Hidden from Commands; tree is available under Show → Tree (`Ctrl+F8`). | Removed the duplicate menu action and `Alt+F10` shortcut. |

## Iteration 25 rename/tree parity pass

| Area | Iteration 25 implementation | Parity note |
|---|---|---|
| Multi-rename ordering | Orders the live preview by original selection, name, extension or modified date, ascending or descending, before assigning counters. | Sorting is deterministic and the applied order matches the preview. |
| Multi-rename presets | Saves, loads, replaces and deletes bounded named presets through atomically committed JSON in the Riker Commander configuration directory. | Preset/status labels still need full localization. |
| Multi-rename undo | Keeps an in-memory journal of the latest successful batch and restores it through collision validation and two-phase sibling staging. | Undo history intentionally does not survive application restart. |
| Tree | Routes `Ctrl+F8` to the embedded recursive lazy tree used by Separate Tree. | Both tree commands share one cross-platform tree implementation rather than distinct Windows-native layouts. |

## Iteration 24 archive-parity pass

| Area | Iteration 24 implementation | Parity note |
|---|---|---|
| Unpack specific files | Lists archive entries without extracting them, presents per-entry selection plus `*`/`?` masks, and sends only selected entries through the existing safe background operation pipeline. | Destination selection uses the native platform folder picker before the entry dialog. |
| Test archives | Reads every file payload through the matching SharpCompress reader, applies the extraction quotas and path/link policy, and reports entry/file/expanded-byte totals for all supported archive families. | Encrypted archives still depend on format support and currently have no password prompt. |

## Iteration 23 menu-parity pass

| Area | Iteration 23 implementation | Parity note |
|---|---|---|
| Separate tree | Replaces the flat child list with a volume-rooted recursive tree, lazily enumerates expanded branches, avoids reparse points and follows the active directory. | Runtime visual verification remains required on all three desktop platforms. |
| Occupied space | Show Occupied Space displays complete directory sizes in the active panel's Full view; Calculate Occupied Space retains the detailed bounded report. Incomplete Show scans also open a warning report. | Scans remain bounded and link-safe; values are recalculated on demand rather than continuously watched. |
| Programs filter | Uses Windows executable/script extensions or native Unix execute bits and keeps directories navigable. | Platform application bundles remain ordinary navigable directories. |
| Background transfers | Adds a Commands entry and dedicated live panel for active and finished work, progress, cancellation, pause/resume and ordering. Copy/move jobs are durably persisted and interrupted jobs restore paused. | Active pause rolls back the current staged file and resumes from a safe file boundary. |

## Iteration 22 menu-parity pass

| Area | Iteration 22 implementation | Parity note |
|---|---|---|
| BinHex 4.0 | Decodes colon-delimited HQX data, reverses BinHex RLE, parses both forks, validates all three CRC-16 values and restores a safe embedded file name. | The cross-platform Files workflow writes the data fork; the validated resource fork remains available in the decode result. |
| Directory hotlist | Adds a Commands-menu entry and `Ctrl+D` chooser backed by the existing persisted favourites service; supports navigate, add current and remove current. | Uses a keyboard-friendly chooser rather than Total Commander's native Windows popup styling. |
| `*v5*` preset | Adds the exact screenshot preset as a case-insensitive name filter. | Applies to the active panel's current directory. |
| Shortcut parity | Adds Mark numpad aliases, `Ctrl+F3`–`Ctrl+F7` sorting, `Ctrl+F10`/`Ctrl+F12` filters and `Alt+Left` history. | Runtime keypad mapping remains subject to Avalonia/platform behavior. |

## Iteration 20 remaining-menu pass

| Area | Iteration 20 implementation | Parity note |
|---|---|---|
| Separate-process search | Starts another Riker Commander process in the active directory with search enabled, using explicit startup options and an intentional single-instance bypass. | Search UI remains Riker Commander's existing name/regex/recursive surface. |
| Mark newer/hide same and selected-only view | Comparison now hides identical/older entries through a reversible path filter; Show can snapshot any selection as the visible set. | Directory changes and **All Files** clear the temporary filter. |
| Network menu | An integrated cross-platform connection manager inventories Windows mapped resources, Linux network mounts and macOS network volumes and supports connect/disconnect/refresh/browse. Windows administrative-share inventory, HTTP/HTTPS/FTP/FTPS download lists, and a network-path replacement for legacy PORT cabling are also command-bound. | Managed authenticated FTP/SFTP panels and physical cable transport remain product-level partials. |
| Panel layout | The same live panel controls can switch between horizontal and vertical arrangement without losing state. | Operational; runtime platform visual verification remains. |
| Separate tree | A persistent active-panel child-directory navigator can be toggled with `Ctrl+Shift+F8`. | Flat current-level navigator; lazy recursive hierarchy remains. |

## Iteration 19 screenshot-parity pass

Iteration 19 audits the five supplied Total Commander 10.50 screenshots directly.
The complete 83-action comparison is maintained in
`docs/TOTAL_COMMANDER_SCREENSHOT_GAP_TRACKER.md`.

| Area | Iteration 19 implementation | Parity note |
|---|---|---|
| Selection files | Mark can save absolute selected paths as UTF-8 and load absolute or active-directory-relative entries through a real open-file picker. | Only nodes visible in the current panel can be restored. |
| Clipboard exports | Mark directly exposes names, full paths, visible details, and path+details. Detail columns follow the active panel. | Tab-separated text; no shell-specific rich clipboard format. |
| Desktop navigation | Commands opens the platform desktop folder in the active panel. | Uses the runtime's desktop location and a user-profile fallback. |
| Folder tab | Show exposes the existing new-tab workflow. | Same model as the existing `Ctrl+T` binding. |

## Iteration 32 behavioral-parity pass

Iteration 32 keeps the 138/138 menu binding coverage and completes the portable
Quick View provider workflow:

| Area | Iteration 32 implementation | Parity note |
|---|---|---|
| External preview providers | Ordered `viewer|name|masks|absolute executable` entries use Total Commander-style `*`/`?` masks. The selected path is passed as one argument without a shell; UTF-8 stdout is displayed in the opposite panel. | Portable equivalent of plugin-provided preview. Windows-only WLX binaries are not loaded. |
| Provider safety | Selection changes cancel stale providers; execution is limited to 15 seconds, preview output to 1 MiB, and diagnostics to 64 KiB. Missing, failed, timed-out, and empty providers report inline. | Prevents blocked panel navigation and unbounded child-process output. |
| Modern documents | DOCX/XLSX/PPTX families and ODT/ODS/ODP are read directly from package XML with DTD/external resolution disabled and archive, entry, and output quotas. | PDF, video, legacy Office and organization-specific formats use external providers. |

## Iteration 33 thumbnail-parity pass

Iteration 33 keeps all 138 menu leaves command-bound and upgrades **Show → Thumbnail
View** from image-only decoding to an extensible, cached workflow:

| Area | Iteration 33 implementation | Parity note |
|---|---|---|
| External thumbnail providers | Ordered `thumbnail|name|masks|absolute executable` entries use Total Commander-style `*`/`?` masks. Providers receive one file argument without a shell and return one encoded image on stdout. | Portable equivalent of plugin-provided PDF, video, document and organization-specific thumbnails; Windows-only WLX/WDX binaries are not loaded. |
| Provider safety | Provider execution is cancellable and limited to 15 seconds, 8 MiB image output and 64 KiB diagnostics. Missing, failed, oversized and invalid-image providers fall back to the normal file icon. | A bad provider cannot block directory navigation or allocate unbounded thumbnail output. |
| Thumbnail cache | Provider output uses a thread-safe 128-entry/64 MiB LRU byte cache keyed by canonical path, source length and UTC write time. UI bitmaps remain consumer-owned and are disposed when thumbnail mode closes. | Metadata changes invalidate stale entries; eviction bounds retained memory. |

## Iteration 34 custom-column parity pass

Iteration 34 keeps all 138 menu leaves command-bound and upgrades **Show → Custom
Columns Mode** from built-in fields only to an ordered provider-backed workflow:

| Area | Iteration 34 implementation | Parity note |
|---|---|---|
| Content providers | `content|column name|masks|absolute executable` entries contribute up to four named columns. The menu accepts `content:<name>` alongside extension, size, date and comment. | Portable executable equivalent of provider-defined content fields; Windows-only WDX binaries are not loaded. |
| Provider safety | Providers start directly with one file argument, never through a shell, and have cancellation, a 5-second limit, 4 KiB value output and 8 KiB diagnostics. Four jobs run concurrently. | Failed, missing, timed-out and oversized providers leave a blank cell without interrupting panel navigation. |
| Value lifecycle | Directory/mode changes cancel stale jobs. A 512-entry LRU cache keys values by provider, canonical source path, file length and UTC write time. | File metadata changes invalidate cached values; providers are run only for matching masks. |

## Iteration 35 authenticated FTP-list pass

Iteration 35 keeps all 138 menu leaves command-bound and upgrades **Net → FTP
Download From List** from anonymous-only transport to a session-authenticated workflow:

| Area | Iteration 35 implementation | Parity note |
|---|---|---|
| FTP/FTPS session | Connect prompts for a user name and masked password, verifies the server, retains the credential in memory only, and discards it on disconnect. | A Total Commander-style remote file panel is not yet integrated; SFTP remains a platform-client handoff. |
| Profile persistence | Profiles store `name|URI|user`; legacy `name|URI` rows still load. Embedded URI credentials are rejected. | Passwords are intentionally never stored by Riker Commander. |
| Authenticated list download | Relative entries resolve against the active profile and reuse credentials only for the exact scheme, IDN host and effective port. | HTTP/HTTPS remains unauthenticated; SFTP list downloads remain outside the managed path. |
| Transaction safety | Each item downloads to a unique temporary path and is committed only after success; failures remove the temporary file and remain visible in the report. | Existing files are preserved by allocating a unique destination name. |

## Iteration 36 visual FTP browser pass

Iteration 36 keeps all 138 menu leaves command-bound and replaces prompt-only FTP
profile entry with a managed connection chooser and remote-file browser:

| Area | Iteration 36 implementation | Parity note |
|---|---|---|
| Connection manager | Editable profile grid supports new, duplicate and delete actions, unique-name/URI validation and atomic `name|URI|user` persistence. | Passwords are intentionally session-only and are never offered as a persisted profile field. |
| Managed browser | Authenticated FTP and explicit FTPS sessions list remote files, navigate below the configured root, expose common metadata and filter dot-prefixed hidden entries. | The browser is modal rather than replacing one of the two main file panels; SFTP remains a platform-client handoff. |
| Remote download | A selected remote file downloads through a unique temporary path and is committed collision-free into the active local panel directory. | Upload, remote rename/delete and recursive directory transfer remain future remote-panel work. |
| Parser and path safety | Unix- and Windows-style FTP listing rows are parsed; unsafe names containing separators are rejected and child names are escaped as one URI segment. | Unrecognized proprietary LIST formats are ignored instead of being guessed. |

## Iteration 37 managed SFTP pass

Iteration 37 keeps all 138 menu leaves command-bound and replaces the external
SFTP-client handoff with the same managed remote-browser workflow used for FTP/FTPS:

| Area | Iteration 37 implementation | Parity note |
|---|---|---|
| Managed SFTP session | Password-authenticated SFTP sessions list and navigate remote directories, show metadata, apply the hidden-file preference, and download selected files transactionally. | The remote browser remains modal rather than replacing a primary file panel. |
| Host-key verification | SFTP connection profiles accept a pinned `SHA256:base64` host-key fingerprint. Connections fail closed if the fingerprint is absent, malformed, or does not match. | Passwords remain session-only; the non-secret fingerprint is persisted with the profile. |
| SFTP list download | Relative and absolute same-authority SFTP entries use the active session credential and pinned host key. Cross-authority credential forwarding remains blocked. | HTTP/HTTPS downloads remain unauthenticated. |
| Session lifecycle | **FTP Disconnect** now clears every managed FTP/FTPS/SFTP session credential and state without leaving an external SFTP process behind. | This screenshot action is now classified as implemented. |

## Iteration 38 primary remote-panel pass

Iteration 38 keeps all 138 menu leaves command-bound and moves the managed remote
provider from a modal browser into the active primary file-panel position:

| Area | Iteration 38 implementation | Parity note |
|---|---|---|
| Primary panel hosting | FTP/explicit-FTPS/SFTP sessions replace the active local panel in place while preserving its tabs and directory state underneath. Disconnect reveals that unchanged local panel. | Matches the screenshot-level Total Commander placement workflow without persisting credentials. |
| Opposite-panel target | The other local panel stays visible and is resolved at download time. F5/download uses a staged unique temporary file, collision-safe commit and target-panel refresh. | Upload, remote rename/delete and recursive/resumed transfer remain tracked product-level enhancements. |
| Live hidden files | The Net-menu command and the remote-panel button update one shared visibility state and immediately re-filter dot-prefixed entries. | The preference persists for later sessions; passwords do not. |
| Session lifecycle | Panel disconnect cancels current work, disposes the credential-bearing view model, clears non-secret session state and restores the local panel. | FTP Connect and FTP Show Hidden Files are now screenshot-classified as implemented. |

## Iteration 39 direct-peer PORT pass

Iteration 39 keeps all 138 menu leaves command-bound and completes the last partial
action in the five supplied Total Commander menu screenshots:

| Area | Iteration 39 implementation | Parity note |
|---|---|---|
| Server/client workflow | **Net → PORT Connection To Other PC** opens a dedicated dialog with Server and Client roles, a selected share root, computer/port fields and a generated one-time access code. | Matches the historical two-PC interaction model without requiring discontinued parallel-port hardware. |
| Direct peer transport | A managed `RIKER-PORT/1` TCP protocol provides authenticated list/download/upload/create-directory/rename/delete primitives with bounded messages and operation timeouts. | Uses current TCP networking in place of a physical parallel cable; it never executes remote programs. |
| Primary panel hosting | An authenticated client session replaces the active local panel with the existing managed remote-panel host and retains the opposite local panel as the F5 download target. | Parent/child navigation, metadata, refresh, hidden-file filtering and disconnect follow the FTP-style behavior described by Total Commander. |
| Safety and lifecycle | The server exposes only one explicit root, rejects absolute/traversal/encoded-separator/reparse-point paths, stages uploads before commit, avoids overwrites and keeps access codes in memory only. Reopening the dialog can stop the process-wide server. | Screenshot classification reaches 83 Implemented, 0 Partial and 0 Missing actions. |

## Iteration 40 remote mutation pass

Iteration 40 retains all 138 menu leaves and all 83 screenshot actions as implemented,
then closes a product-level dual-panel gap shared by the Net-menu remote workflows:

| Area | Iteration 40 implementation | Parity note |
|---|---|---|
| Local-to-remote transfer | The selected/current file in the opposite local panel uploads with `Shift+F5`; a case-insensitive collision allocates `name (n).ext` instead of overwriting. | Single-file upload is integrated for FTP, explicit FTPS, SFTP and PORT. Recursive/resumed/background transfers remain tracked. |
| Remote mutations | `F7` creates a directory, `F6` renames the selected item, and `Delete` removes a file or empty directory after exact-name confirmation. Visible buttons expose the same actions. | Unsafe names and existing targets are rejected before transport dispatch. |
| Provider transport | FTP uses command-specific requests, SFTP uses the pinned-host-key managed client, and PORT reuses its authenticated sandboxed primitives. | Credentials remain session-only; no operation invokes a shell. |
| Regression coverage | Planner tests cover unsafe names and collision allocation; provider-neutral mutation tests exercise upload, rename, create and delete through an authenticated loopback PORT server. | Platform FTP/FTPS/SFTP end-to-end testing still requires reachable test servers. |

## Iteration 18 behavioral-parity pass

Iteration 18 keeps the 121/121 binding coverage and replaces the Quick View
placeholder behavior with an integrated opposite-panel preview:

| Area | Iteration 18 implementation | Parity note |
|---|---|---|
| Quick View | `Ctrl+Q` and the Show-menu command replace the inactive panel with a live preview of the selected file. Changing selection reloads the preview; changing active panel moves the preview to the newly inactive side. | Matches Total Commander's opposite-panel workflow for local files. |
| Text and binary preview | Reads bounded 256 KiB pages through `IFileViewerService`, detects probable binary content, switches to hexadecimal automatically, and exposes previous/next page controls. | Read-only and bounded; legacy code-page selection remains in the full F3 viewer. |
| Image preview | Decodes common local image formats up to 50 MiB and fits them inside the opposite panel. Unsupported or damaged images fail safely without breaking panel navigation. | Video, PDF, Office and plugin-defined previews remain outside the built-in renderer. |
| Lifecycle safety | Selection changes cancel stale loads; closing Quick View releases image resources; all failures are shown inside the preview panel. | Operational without modal dialogs. |

## Iteration 41 duplicate finder pass

Iteration 41 adds the first genuinely new product capability beyond the 138-leaf
baseline: a Commands-menu duplicate-file finder. This grows the inventory to 139
leaves (137 command-bound-and-rated-Full plus the two retained Hidden entries);
see `TOTAL_COMMANDER_COMPATIBILITY_TRACKER.md` row C20 for the authoritative entry.

| Area | Iteration 41 implementation | Parity note |
|---|---|---|
| Commands → Search For Duplicate Files... | New menu entry (`FindDuplicateFiles`) scans selected/current directories recursively using the existing link-safe `FileSystemAnalysis.EnumerateFiles` helper. | Not a literal Total Commander menu leaf - TC exposes this as a checkbox inside Find Files' Advanced tab rather than a standalone command. |
| Detection algorithm | Groups candidates by file size, then a cheap 64 KB partial SHA-256 hash, then a full-file SHA-256 hash; an optional "Verify byte-for-byte" toggle adds an actual byte comparison on top of the hash match. | Progressive filtering keeps expensive full-file hashing limited to already-strong candidates. |
| Review-first safety | Scan results only ever populate a grid for review; "Select all but first in each group" defaults to keeping the oldest file per group selected for removal, and deletion always routes through `ITrashCanService` (recycle bin, never permanent delete). | Matches the tracker's "never delete automatically" requirement for TC-FULL-003. |
| Export | A text report groups duplicates with `[keep]`/`[dupe]` markers per entry, written to a user-chosen folder/file name. | Mirrors Total Commander's duplicate-search result export workflow. |
| Regression coverage | 24 new tests (`DuplicateFinderPlannerTests`, `DuplicateFinderDialogViewModelTests`) cover grouping, minimum-size filtering, byte-for-byte verification, cancellation, permission/missing-file handling and the full scan/select/trash/export view-model flow. | `RikerCommander.ViewModels.Tests` 1102/1102; full-solution `dotnet build` clean. |


## Iteration 17 behavioral-parity pass

Iteration 17 keeps the 121/121 binding coverage while separating menu entries
that previously reused a generic command:

| Area | Iteration 17 implementation | Parity note |
|---|---|---|
| Calculate occupied space | `Ctrl+L` scans the selected/current nodes with per-root totals, file/directory counts, skipped-entry reporting and bounded, link-safe traversal. | Runs asynchronously; results are shown in a report instead of updating directory-size cells. |
| Show occupied space | `Shift+Alt+Enter` scans every visible panel entry and reports per-entry and grand totals. | Directory nodes do not currently expose a mutable size column, so the report is authoritative. |
| Directory tree | `Alt+F10` / `Ctrl+F8` build an indexed, alphabetic, bounded tree and allow navigation by directory number. | Navigable report/index workflow rather than an embedded expandable tree control. |
| Keyboard shortcut help | The Help-menu shortcut entry generates a dedicated binding reference and identifies the custom `hotkeys.txt` path. | Custom bindings are still reloaded at startup. |
| Path-entry shortcut | `Alt+D` focuses the directory selector after `Ctrl+L` was aligned with Total Commander occupied-space semantics. | Operational. |

## Iteration 16 behavioral-parity pass

Iteration 16 keeps the 121/121 binding coverage and replaces several iteration
15 configuration placeholders with runtime behavior:

| Area | Iteration 16 implementation | Parity note |
|---|---|---|
| Thumbnail mode | Image files up to 50 MiB are decoded on demand only while thumbnail mode is active; damaged/unsupported images fall back to their normal icon. Preview bitmaps are released when leaving thumbnail mode. | Video/PDF/document thumbnails still use their type icon. |
| Internal content compare | The internal command performs a BOM-aware, bounded side-by-side text comparison and reports line-level differences separately from the binary SHA-256/byte-offset comparison. | The report is read-only and bounded to 100,000 compared lines and 200 displayed differences. |
| Internal associations | `wildcard|executable` rules now launch the matched executable with the selected path as one argument; unmatched files fall back to the operating-system Open With workflow. | Executable arguments are intentionally not shell-expanded. |
| Button bar | `button-bar.txt` entries render as working buttons at startup and run in the active directory with `CAM_DIR` set. | Text-defined bar rather than drag-and-drop designer. |
| Main menu customization | `main-menu.txt` command-ID visibility overrides are applied to real menu leaves at startup. | Restart is required after editing. |
| Hotkeys | Valid `gesture|command-id` entries are loaded at startup; a custom gesture replaces the same built-in gesture. Invalid entries are ignored without removing safety bindings. | Restart is required after editing. |
| Saved session | Saved panel directories, panel modes and FTP hidden-file preference are restored after both panels are registered. Invalid or missing directories are ignored independently. | Window geometry is still host-owned. |

## Iteration 15 implementation detail

| Previously disabled item | Implementation | Parity note |
|---|---|---|
| Disconnect FTP | Clears persisted Riker Commander FTP handoff state and identifies the disconnected URI. | An external protocol client is a separate process and may remain open. |
| Show hidden files on FTP | Toggles and persists Riker Commander's remote hidden-file preference. | External clients may maintain their own setting. |
| Brief list | Name-focused panel with detail columns hidden. | Operational. |
| Full list | Restores extension, size and date columns. | Operational. |
| Comments | Loads `descript.ion` comments into a dedicated panel column. | Operational for local files. |
| Tree | Generates and opens the recursive directory-tree report. | Report, not an embedded expandable tree control. |
| Thumbnails | Switches to a large-row icon presentation. | Content-preview decoding is not yet implemented. |
| Custom columns | Validates, saves and applies extension/size/date/comment column selections. | Operational for the supported columns. |
| Custom view modes | Loads named column sets from `view-modes.txt`. | Operational for the supported columns. |
| Button bar | Creates/opens a persistent `label|command` registry. | Text editor rather than drag-and-drop designer. |
| Main menu | Creates/opens a stable command-ID visibility registry. | Text editor; the built-in safety menu remains available. |
| Edit settings files | Opens the platform Riker Commander configuration directory. | Operational. |
| Save position | Atomically saves active and target panel directories. | Window geometry is owned by the host window and is not captured here. |
| Save settings | Atomically saves panel directories, display modes and FTP hidden state. | Operational session snapshot; automatic restore is future work. |
| Configure hotkeys | Creates/opens an Avalonia-gesture to command-ID registry. | Text editor; static safety bindings remain active. |
| Internal associations | Creates/opens a wildcard-to-application registry. | Text editor; OS Open With remains the execution fallback. |
| Plugins | Creates/opens a typed plugin registry. | Registration editor only; no third-party binary ABI is claimed. |

## Implemented command families

- Active-panel dispatch resolves the active panel at execution time.
- File operations include viewer/editor, copy/move/rename/delete, pack/extract,
  CRC32/MD5/SHA checksum manifests, attributes, comparison, split/combine,
  MIME/Base64/UUE/XXE transfer encoding and printing.
- Selection includes groups, all/none/invert, extension, saved selection and
  opposite-panel comparisons.
- Navigation includes history, parent/root, panel swap/equalize, branch view,
  terminal and directory-tree reporting.
- Display includes brief/full/comments/large-icon/custom modes, filtering,
  native order, sorting, reverse and refresh.
- Network includes in-panel FTP/FTPS/SFTP sessions, exact-authority authenticated
  list downloads, live hidden-file state and Windows network-drive/share administration.
- Configuration includes the existing settings UI, text registries for advanced
  customization and atomic panel/session snapshots.
- Both context-menu Paste entries target
  `ClipboardOperationsViewModel.PasteFromClipboardCommand`.

## Verification rules

1. Every leaf in `MenuView.xaml` contains a command binding; no enabled leaf is a
   clickable no-op.
2. Every `MenuCommandIds` value referenced by XAML has a dispatcher case.
3. Menu commands resolve the active panel when executed.
4. Destructive commands reuse existing confirmation, trash, conflict and
   operation-state services.
5. Product-parity boundaries are recorded here and in the release notes rather
   than hidden behind disabled controls.
