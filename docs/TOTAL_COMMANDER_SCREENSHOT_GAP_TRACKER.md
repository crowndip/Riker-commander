# Total Commander 10.50 screenshot parity tracker

Baseline: the five user-supplied screenshots of the **Files**, **Mark**, **Commands**, **Net**, and **Show** menus in Total Commander 10.50 (x64).

This tracker measures behavioral parity, not just whether a menu leaf is bound. A command is **Implemented** only when the screenshot action has a usable Riker Commander path. **Partial** identifies a narrower cross-platform substitute or a placement/behavior mismatch. **Missing** means no equivalent workflow is currently integrated. Version-qualified statuses identify the iteration in which the behavior became usable.

**Historical scope:** the counts below record usable screenshot-action implementations,
not full Total Commander compatibility. The stricter, current assessment of all 138 menu
leaves is in [TOTAL_COMMANDER_COMPATIBILITY_TRACKER.md](TOTAL_COMMANDER_COMPATIBILITY_TRACKER.md),
including missing defining behaviors and limitations not reflected in these historical counts.

## Summary

| Menu | Screenshot actions | Implemented | Partial | Missing |
|---|---:|---:|---:|---:|
| Mark | 16 | 16 | 0 | 0 |
| Files | 19 | 19 | 0 | 0 |
| Commands | 14 | 14 | 0 | 0 |
| Net | 11 | 11 | 0 | 0 |
| Show | 23 | 23 | 0 | 0 |
| **Total** | **83** | **83** | **0** | **0** |

Counts treat each visible screenshot action as one row. Submenu parents are counted when the screenshot exposes them as selectable/configurable modes.

## Mark

| Screenshot action | Status | Riker Commander behavior / difference |
|---|---|---|
| Select Group… | Implemented | Wildcard prompt supports `*`, `?`, and semicolon-separated masks; the screenshot `Num +` alias is bound. |
| Unselect Group… | Implemented | Removes matching visible nodes from the active-panel selection; the screenshot `Num -` alias is bound. |
| Select All | Implemented | Selects all eligible visible nodes; `Ctrl+A` and `Ctrl+Num +` are bound. |
| Unselect All | Implemented | Clears the active-panel selection; `Ctrl+Num -` is bound. |
| Invert Selection | Implemented | Inverts the active-panel selection; `Num *` is bound. |
| Select All With Same Extension | Implemented | Exposed as **Select by extension**, uses the focused file's extension, and binds `Alt+Num +`. |
| Save Selection | Implemented | Stores an in-memory snapshot for the panel. |
| Restore Selection | Implemented | Restores the in-memory snapshot against visible nodes; `Num /` is bound. |
| Save Selection To File | Implemented in 0.4.4 | Saves selected absolute paths as UTF-8, one path per line. Parent navigation is excluded. |
| Load Selection From File | Implemented in 0.4.4 | Loads absolute, relative, quoted, CRLF/LF, and BOM-prefixed list entries; relative entries resolve against the active directory. Only visible matching nodes are selected. |
| Copy Selected Names To Clipboard | Implemented | Copies selected names, or the focused node when there is no multi-selection. |
| Copy Names With Path To Clipboard | Implemented in 0.4.4 | Existing full-path export is now directly exposed in Mark. |
| Copy To Clipboard With All Details | Implemented in 0.4.4 | Exports name plus currently visible extension, size, date, and comment columns as tab-separated text. |
| Copy To Clipboard With Path+Details | Implemented in 0.4.4 | Exports full path plus currently visible detail columns as tab-separated text. |
| Compare Directories | Implemented | Opens comparison options, then replaces marks in both pane listings with missing or different files. Default equality checks case-insensitive filename, exact byte size, and last-modified time; filename-only, case-sensitive, and independent size/time modes are available. Contents, folders, and parent navigation are excluded. Marks survive switching panes. |
| Mark Newer, Hide Same Files | Implemented in 0.5.0 | Marks active-panel entries that are newer, missing, different in size, or different in type, then applies the reversible selected-path view so matching/older entries are hidden. **Show → All Files** restores the panel. |

## Files

| Screenshot action | Status | Riker Commander behavior / difference |
|---|---|---|
| Change Attributes… | Implemented | Supports read-only, hidden, system, archive, and normal flags for selected nodes. |
| Pack… | Implemented | Uses the archive operation pipeline. |
| Unpack Specific Files… | Implemented in 0.5.4 | Opens a dedicated archive-entry picker with per-entry checkboxes, select all/none, and semicolon-separated `*`/`?` masks. Only the chosen files/directories are sent through the existing safe, quota-limited, rollback-capable background extraction pipeline. |
| Test Archive(s) | Implemented in 0.5.4 | Streams every file in each supported ZIP, 7z, TAR, GZip, BZip2, XZ, and LZip family through the archive decoder, validates safe paths and links, enforces entry/expanded-size quotas, exercises format integrity checks, and reports entry/file/expanded-byte counts. |
| Compare By Content… | Implemented in 0.5.6 | Opens a synchronized two-column comparison grid with inserted/removed-line alignment, previous/next difference navigation, per-row left↔right copying, and atomic save of either text file while preserving BOM encoding and newline style. Binary files open as bounded, read-only aligned hexadecimal rows. |
| Associate With… | Implemented | Delegates to the operating-system association workflow. |
| Internal Associations… | Implemented in 0.5.7 | Opens an ordered visual rule editor with add/remove/reorder controls, executable browsing, validation, duplicate-mask prevention and atomic persistence. Existing `wildcard|executable` files remain compatible, and the first matching rule opens the selected file. |
| Properties… | Implemented | Uses the node properties workflow. |
| Calculate Occupied Space… | Implemented in 0.5.3 | Performs a bounded, link-safe scan, writes calculated directory sizes into the active file-list size column, supports size sorting after calculation, and retains the detailed report. |
| Multi-Rename Tool… | Implemented in 0.5.5 | Safe two-phase preview/apply supports regex, counters, case conversion, per-row inclusion, deterministic name/extension/date ordering before counter assignment, persistent named presets, and collision-safe undo of the most recent successful batch. Undo refuses to overwrite names occupied after the rename. |
| Edit Comment… | Implemented | Commands edits each selected/current file's `descript.ion` comment in-app, supports removal, preserves other entries, and refreshes the panel. |
| Print | Implemented in 0.5.8 | All three Print submenu actions open a dedicated preview and native queue chooser. Directory and recursive-directory listings are bounded and reparse-point safe. The dialog supports printer discovery, copies, paper size and orientation; CUPS receives those options directly, while Windows uses the selected queue through the registered application's `PrintTo` verb and the printer driver's configured layout. Process arguments are isolated from the shell. |
| Split File… | Implemented | Splits into numbered parts. Crash-safe transaction/rollback is not yet applied. |
| Combine Files… | Implemented | Combines consecutive `.001`, `.002`, … parts. |
| Encode File (MIME,UUE,XXE)… | Implemented in 0.5.1 | The menu prompts for MIME/Base64, UUE, or XXE and writes a compatible text transfer file with the original safe file name. |
| Decode File (MIME,UUE,XXE,BinHex)… | Implemented in 0.5.2 | MIME/Base64, UUE, XXE, and classic BinHex 4.0/HQX decoding are integrated. BinHex validates framing, run-length data, header/data/resource CRC-16 values, lengths, and the embedded safe file name before writing the data fork. |
| Create Checksum File(s) (CRC32, MD5, SHA1)… | Implemented in 0.5.1 | Creates Total Commander-compatible CRC32/SFV, MD5, and SHA-1 manifests; SHA-256 and SHA-512 remain available as stronger options. |
| Verify Checksums | Implemented in 0.5.1 | Verifies SFV, MD5, SHA-1, SHA-256, and SHA-512 manifests with path-containment, duplicate-path, missing-file, mismatch, and symbolic-link protections. |
| Quit | Implemented | Application exit command is connected. |

## Commands

| Screenshot action | Status | Riker Commander behavior / difference |
|---|---|---|
| CD Tree… | Hidden by request | The duplicate Commands entry and `Alt+F10` shortcut are removed; the same tree remains available under Show → Tree (`Ctrl+F8`). |
| Search… | Fully implemented | Opens the integrated advanced-search workflow from the active panel. |
| Search in separate Process… | Fully implemented | Launches an isolated second Riker Commander process at the active directory and opens the integrated search workflow on startup using dedicated `--new-instance`, `--path`, and `--search` options. |
| Volume Label… | Fully implemented | Prompts with the current volume label, supports clearing it on Windows, and displays refreshed format/capacity/free-space information. Unsupported label changes on other platforms are reported explicitly. |
| System Information… | Fully implemented | Reports application/version, operating system/runtime, process memory, panel locations, and mounted-volume details. |
| Synchronize Dirs… | Implemented in 0.5.6 | Dedicated preview grid supports per-row selection, preview/left→right/right→left/newer-wins modes, include/exclude masks, timestamp tolerance, optional streamed SHA-256 content comparison, conflict reporting, directional deletion propagation, reparse-point-safe scanning, staged copies, and rollback-aware staged deletion. |
| Directory Hotlist | Implemented in 0.5.2 | **Commands → Directory Hotlist** and `Ctrl+D` open the persisted favourites chooser. A numbered entry navigates the active panel; `+` adds and `-` removes the current directory. |
| Go Back | Implemented | Active-tab history navigation is connected. |
| Open command prompt window | Implemented | Launches the configured platform terminal in the active directory. |
| Branch View (With Subdirs) | Implemented | Existing recursive branch projection is toggled with `Ctrl+B`. |
| Open Desktop Folder | Implemented in 0.4.4 | Resolves the platform desktop folder and navigates the active panel to it. |
| Background Transfer Manager… | Implemented in 0.5.9 | Copy and move jobs use an atomically persisted serial queue. The manager shows queued/running/paused state, progress, pause/resume, cancellation and up/down ordering. An interrupted active file is transactionally rolled back; unfinished work restores paused after restart and resumes from a safe file boundary. |
| Source<->Target | Implemented | Swaps left/right panel directories with `Ctrl+U`. |
| Target=Source | Implemented | Sets the inactive panel directory equal to the active panel directory. |

## Net

| Screenshot action | Status | Riker Commander behavior / difference |
|---|---|---|
| Network Connections… | Implemented in 0.6.1 | Opens an integrated connection manager that inventories Windows mapped resources, Linux network mounts and macOS network volumes. It can connect, disconnect, refresh and browse without shell interpolation; Windows uses `net use`, Linux uses GIO, and macOS delegates authenticated mounting to the native network-volume workflow. Credentials are requested and retained by the OS, not Riker Commander. |
| Disconnect Network Drives… | Implemented | Windows `net use … /delete` integration is present. |
| Share Current Directory… | Implemented | Windows `net share` integration is present. |
| Unshare Directory… | Implemented | Windows share removal is present. |
| Show Admin Shares | Implemented in 0.5.0 | On Windows, runs the native `net share` inventory and opens a report, including administrative shares whose names end in `$`. Other platforms report that the Windows-only feature is unavailable. |
| FTP Connect… | Implemented in 0.6.8 | Opens a visual saved-connection chooser, establishes an authenticated FTP/explicit-FTPS/SFTP session, and replaces the active local panel in place with a managed remote panel. The live panel supports parent/child navigation, metadata, refresh, hidden-file filtering, collision-safe F5 downloads to the opposite local panel, explicit disconnect, session-only credentials and pinned SFTP host keys. |
| FTP New Connection… | Implemented in 0.6.7 | Opens a visual profile manager with editable name/server/user/host-key columns plus new, duplicate and delete actions. It validates unique names and credential-free FTP/FTPS/SFTP URLs and atomically persists backward-compatible rows without passwords. SFTP connections require a pinned SHA-256 host key. |
| FTP Disconnect | Implemented in 0.6.7 | Clears the managed FTP/FTPS/SFTP session, discards its in-memory credential and pinned-key state, and clears persisted non-secret state. No external SFTP process is left running. |
| FTP Show Hidden Files | Implemented in 0.6.8 | The Net-menu command immediately re-filters the open primary remote panel, the panel button updates the same state, and the preference is persisted for later FTP/FTPS/SFTP sessions. |
| FTP Download From List… | Implemented in 0.6.7 | Reads an UTF-8 line list, resolves relative entries against the active profile, reuses session credentials only for the exact scheme/host/port, downloads HTTP/HTTPS/FTP/explicit-FTPS/SFTP entries transactionally into the active panel, avoids overwrites, refreshes the panel, and reports every result. SFTP host keys are pinned; embedded URI credentials and cross-origin credential forwarding are rejected. |
| PORT Connection To Other PC… | Implemented in 0.6.9 | Preserves Total Commander's two-PC Server/Client workflow with an integrated session dialog. The server exposes one explicit directory through an authenticated TCP peer protocol; the client verifies the one-time access code and opens the peer in the active primary panel with metadata, navigation, hidden-file filtering, F5 download and disconnect. Access codes are session-only. The transport rejects traversal and reparse-point access, bounds message/directory sizes and operation time, and includes tested upload, create-directory, rename and delete primitives. Current systems use TCP instead of discontinued physical parallel-cable hardware; the dialog limits the unencrypted peer stream to a trusted local network. |

Riker Commander also exposes **Connect Network Drive** and **Send Files by E-mail**, which are useful extensions but are not visible in the supplied Net screenshot.

## Show

| Screenshot action | Status | Riker Commander behavior / difference |
|---|---|---|
| Brief | Implemented | Name-focused list mode. |
| Full | Implemented | Restores extension, size, and date columns. |
| Comments | Implemented | Loads `descript.ion` comments into a column. |
| Custom Columns Mode | Implemented in 0.6.4 | Built-in columns can be combined with up to four ordered `content:<name>` fields from the plugin registry. Providers use Total Commander-style masks, one-argument/no-shell execution, cancellation, concurrency/time/output limits and metadata-invalidated caching. |
| Custom View Modes | Implemented in 0.5.7 | Opens a visual named-mode editor with column checkboxes, ordered directory masks, folder browsing, atomic persistence and immediate application. Both panels automatically apply the first matching mode after directory navigation; legacy two-field mode files remain compatible. |
| Tree | Implemented in 0.5.5 | `Ctrl+F8` now switches to the embedded recursive tree, sharing the lazy, reparse-point-safe navigator used by Separate Tree instead of opening the former indexed text report. |
| Separate Tree | Implemented in 0.5.3 | `Ctrl+Shift+F8` toggles a persistent recursive tree rooted at the active volume. Branches load lazily, reparse points are not traversed, the current path is expanded automatically, and selecting a node navigates the active panel. |
| Thumbnail View | Implemented in 0.6.3 | Local images up to 50 MiB decode on demand. Ordered `thumbnail` providers add PDF, video, document and organization-specific previews through one-argument/no-shell execution with cancellation, time/output limits and invalid-image fallback. Provider output is retained in a metadata-invalidated 128-entry/64 MiB LRU cache; UI bitmaps are disposed when the mode closes. |
| Quick View Panel | Implemented in 0.6.2 | Opposite-panel preview follows selection and supports bounded paged text, automatic hex, images, modern Microsoft Office/OpenDocument text, and ordered wildcard external providers for PDF, video, legacy Office, and organization-specific formats. Providers run without a shell, receive one path argument, and have cancellation, timeout, output, and diagnostic limits. The portable provider contract does not load Windows-only Total Commander WLX binaries. |
| Vertical Arrangement | Implemented in 0.5.0 | Dynamically switches the existing two live panels and splitter between side-by-side and stacked layouts without recreating panel view models. |
| New Folder Tab | Implemented in 0.4.4 | Existing `Ctrl+T` tab creation is now also exposed in Show. |
| All Files | Implemented | Clears the active search/filter. |
| Programs | Implemented in 0.5.3 | Uses the standard Windows executable/script extensions and native Unix execute permission bits while preserving directory navigation. |
| `*v5*` preset | Implemented in 0.5.2 | A dedicated Show-menu entry applies the screenshot preset as a case-insensitive, current-directory name filter. |
| Custom… | Implemented | Opens/toggles the active panel's search/filter UI. |
| Only Selected Files | Implemented in 0.5.0 | Snapshots selected paths into a panel-local view filter. **All Files**, or changing directory, clears the filter. File-watcher inserts also respect it. |
| Sort by Name | Implemented | Connected. |
| Sort by Extension | Implemented | Connected. |
| Sort by Time | Implemented | Exposed as date/time sort. |
| Sort by Size | Implemented | Connected. |
| Unsorted | Implemented | Native enumeration order mode. |
| Reversed Order | Implemented | Reverses the active sort. |
| Reread Source | Implemented | Refreshes the active panel with `Ctrl+R`. |

## Cross-cutting differences

- The supplied reference uses English labels and icon/separator grouping. Iteration 30 aligns all 148 literal menu headers to the English Total Commander-style wording while preserving every command binding. Resource-backed top-level labels remain localizable.
- Total Commander is Windows-first and plugin-rich. Riker Commander deliberately keeps cross-platform abstractions, so network, shell, viewer, packer, and content-plugin parity cannot be claimed from command binding alone.
- Several implemented actions produce bounded reports instead of Total Commander-style dedicated windows. Those are tracked as partial when the workflow materially differs.
- Shortcut text in a menu label is not proof that the key is routed. The screenshot Mark numpad aliases and Show sorting/filter shortcuts are now explicitly bound; runtime keypad behavior still requires platform testing.

## Iteration 32 / version 0.6.2 change record

- Added ordered wildcard Quick View providers through the existing plugin registry.
- Added argument-isolated, no-shell execution with cancellation, a 15-second timeout, 1 MiB output limit, and inline failure reporting.
- Added non-extracting, DTD-disabled, quota-limited text preview for modern Microsoft Office and OpenDocument packages.
- Added five regression tests for provider parsing/matching, process isolation, document extraction, and package-entry quotas.
- Kept all **138/138** main-menu leaves command-bound and raised screenshot behavioral coverage to **75 Implemented**, **8 Partial**, and **0 Missing** actions.

## Iteration 33 / version 0.6.3 change record

- Added ordered external thumbnail providers through the existing plugin registry.
- Added one-argument/no-shell execution with cancellation, a 15-second timeout, an 8 MiB image limit, a 64 KiB diagnostic limit and safe fallback for invalid output.
- Added a thread-safe, metadata-invalidated 128-entry/64 MiB LRU encoded-thumbnail cache.
- Added four regression tests for provider parsing, argument isolation, cache eviction/immutability and source-change invalidation.
- Kept all **138/138** main-menu leaves command-bound and raised screenshot behavioral coverage to **76 Implemented**, **7 Partial**, and **0 Missing** actions.

## Iteration 34 / version 0.6.4 change record

- Added ordered `content|column name|masks|absolute executable` provider entries and selectable `content:<name>` custom-column tokens.
- Added four live provider column slots to both file panels while preserving built-in extension, size, date and comment columns.
- Added one-argument/no-shell execution, cancellation on mode/directory change, a 5-second timeout, 4 KiB value and 8 KiB diagnostic limits, and four-job concurrency.
- Added a 512-entry LRU value cache invalidated by provider identity, canonical path, source length and UTC write time.
- Added four regression tests for registry validation, ordered/limited selection, argument isolation and cache eviction/invalidation.
- Kept all **138/138** menu leaves command-bound and raised screenshot behavioral coverage to **77 Implemented**, **6 Partial**, and **0 Missing** actions.

## Iteration 35 / version 0.6.5 change record

- Added credential-free `name|URI|user` FTP profile persistence with backward compatibility for two-field profiles.
- Added a password-masked FTP/FTPS credential dialog; passwords are retained only in the active process and never written to profile or state files.
- Added a managed FTP/explicit-FTPS connection test and session lifecycle for connect/disconnect.
- Reused the active credential for list downloads only when scheme, IDN host and effective port exactly match the connected authority.
- Preserved transactional temporary-file download/commit, unique destination naming, active-panel refresh and per-item reporting.
- Added regression coverage for profile round trips, embedded-credential rejection and same-authority credential isolation.
- Kept all **138/138** menu leaves command-bound and raised screenshot behavioral coverage to **78 Implemented**, **5 Partial**, and **0 Missing** actions.

## Iteration 36 / version 0.6.6 change record

- Replaced prompt-only FTP profile entry with a visual connection manager supporting create, edit, duplicate, delete, validation and atomic persistence.
- Added a managed FTP/explicit-FTPS remote browser with directory navigation, metadata, hidden-file filtering and transactional single-file downloads into the active local panel.
- Reused session-only credentials without writing passwords to profile, state, report or destination files.
- Added Unix and Windows FTP directory-listing parsers plus path-segment and profile-validation regression tests.
- Kept all **138/138** menu leaves command-bound and raised screenshot behavioral coverage to **79 Implemented**, **4 Partial**, and **0 Missing** actions.

## Iteration 37 / version 0.6.7 change record

- Replaced external SFTP-client handoff with managed password-authenticated SFTP browsing and selected-file downloads.
- Added mandatory pinned SHA-256 SFTP host-key verification and fail-closed profile validation.
- Added authenticated SFTP entries to **FTP Download From List** with exact-authority credential and host-key isolation.
- Updated disconnect and hidden-file behavior to cover managed FTP, explicit FTPS and SFTP sessions consistently.
- Added regression coverage for SFTP profile persistence, fingerprint validation and remote-path containment.
- Kept all **138/138** menu leaves command-bound and raised screenshot behavioral coverage to **80 Implemented**, **3 Partial**, and **0 Missing** actions.

## Iteration 38 / version 0.6.8 change record

- Replaced the modal remote browser launch with a managed FTP/explicit-FTPS/SFTP view hosted directly in the active primary file-panel position.
- Preserved the opposite local panel as the download target and added panel activation, F5 download, refresh, parent/child navigation and explicit disconnect controls.
- Made **Net → FTP Show Hidden Files** immediately re-filter the open remote panel while preserving the session preference.
- Added regression coverage for live hidden-file projection and remote-panel placement/teardown.
- Kept all **138/138** menu leaves command-bound and raised screenshot behavioral coverage to **82 Implemented**, **1 Partial**, and **0 Missing** actions.

## Iteration 39 / version 0.6.9 change record

- Replaced the network-path substitute behind **PORT Connection To Other PC** with a dedicated Server/Client dialog and managed direct-peer protocol.
- Added a sandboxed server rooted at one selected directory, one-time session access codes, bounded TCP operations, transactional uploads, collision-safe client downloads and traversal/reparse-point protections.
- Reused the primary remote-panel host for peer metadata, navigation, hidden-file filtering, F5 download and disconnect.
- Added regression coverage for access-code and URI validation, authenticated end-to-end file operations, and remote-path containment.
- Aligned Net-menu ordering and the `Ctrl+N` / `Ctrl+Shift+F` FTP aliases with the supplied Total Commander reference.
- Kept all **138/138** menu leaves command-bound and raised screenshot behavioral coverage to **83 Implemented**, **0 Partial**, and **0 Missing** actions.

## Iteration 40 / version 0.7.0 change record

- Added dual-panel remote mutation controls to the managed FTP/FTPS/SFTP/PORT panel: collision-safe single-file upload, create directory, rename, and confirmed delete.
- Added `Shift+F5`, `F6`, `F7`, and `Delete` remote-panel bindings while retaining `F5` for remote-to-local download.
- Added provider-neutral regression coverage for name safety, collision allocation, upload, rename, create-directory, and delete.
- Screenshot behavioral coverage remains **83 Implemented**, **0 Partial**, and **0 Missing** actions; this pass closes a product-level remote-panel gap rather than adding a new screenshot row.

## Iteration 31 / version 0.6.1 change record

- Replaced **Net → Network Connections…** platform-folder handoff with an integrated cross-platform connection manager.
- Added active connection discovery for Windows `net use`, Linux mount tables, and macOS network volumes.
- Added connect, disconnect, refresh and browse workflows with argument-list-only native process execution and OS-owned authentication.
- Added parser and command-planning regression tests for Windows, Linux and macOS.
- Kept all **138/138** main-menu leaves command-bound and raised screenshot behavioral coverage to **74 Implemented**, **9 Partial**, and **0 Missing** actions.

## Iteration 27 / version 0.5.7 change record

- Replaced text-editor-only internal-association configuration with an ordered visual editor, executable picker, validation and atomic persistence.
- Replaced prompt-based custom-view selection with a visual mode manager supporting named column layouts, ordered directory masks, manual apply and automatic per-panel switching after navigation.
- Preserved backward compatibility with the existing `wildcard|executable` and `name|columns` text formats.
- Added persistence, compatibility, ordering, wildcard-matching and validation regression tests.
- Kept main-menu coverage at **138/138** command-bound leaves and raised screenshot behavioral coverage to **71 Implemented**, **12 Partial**, and **0 Missing** actions.

## Iteration 28 / version 0.5.8 change record

- Replaced directory-report opening and default file opening with a dedicated print-preview and printer-selection dialog for all three **Files → Print** actions.
- Added Windows native queue discovery and `Print`/`PrintTo` submission plus CUPS `lpstat` discovery and `lp` submission on Linux/macOS.
- Added copies, paper-size and portrait/landscape controls; CUPS receives explicit job options and Windows keeps the selected driver's configured layout.
- Added bounded, reparse-point-safe current/recursive directory-listing documents and argument-list-only process launch to prevent shell interpolation.
- Added six regression tests for Windows/CUPS queue parsing, default ordering, safe argument construction, PowerShell literal escaping, recursion and listing limits.


## Iteration 30 / version 0.6.0 change record

- Completed the full source, namespace, project, solution, executable, package, storage, resource and deployment rename to **Riker Commander**.
- Replaced all 148 hard-coded Czech menu headers with English labels aligned to the supplied Total Commander screenshots.
- Added original Riker Commander PNG/ICO/ICNS branding assets and applied the name to the window title, About dialog, desktop entry and bundle metadata.
- Changed the default to the light theme to keep the initial visual presentation close to the supplied classic Total Commander reference.
- Kept all **138/138** main-menu leaves command-bound and retained screenshot behavioral coverage at **73 Implemented**, **10 Partial**, and **0 Missing** actions.

## Iteration 29 / version 0.5.9 change record

- Routed copy and move operations through a serial, atomically persisted background-transfer queue.
- Added restart recovery: interrupted jobs are restored paused for explicit inspection and resume.
- Added per-transfer pause/resume, cancellation and up/down queue ordering to the manager.
- Active pause cancels the current staged file safely and rebuilds only unfinished work; matching destination metadata avoids repeating already committed files.
- Added queue persistence and restart-resume regression tests.
- Kept main-menu coverage at **138/138** command-bound leaves and raised screenshot behavioral coverage to **73 Implemented**, **10 Partial**, and **0 Missing** actions.

## Iteration 19 / version 0.4.4 change record

- Added persistent selection-file save/load with a dedicated open-file picker and portable line-oriented codec.
- Added direct Mark-menu access to names, full paths, visible details, and path+details clipboard exports.
- Changed detail export to follow the active panel's visible extension, size, date, and comment columns.
- Added Commands → Open Desktop Folder.
- Added Show → New Folder Tab, reusing the existing tab model and `Ctrl+T` behavior.
- Added codec regression tests and retained complete command binding/dispatcher coverage.

## Iteration 20 / version 0.5.0 change record

- Closed all seven screenshot rows previously classified as **Missing**; remaining differences are explicitly **Partial**, not hidden.
- Added a real second-process search startup path and preserved normal single-instance behavior.
- Added Windows administrative-share inventory and list-driven transactional HTTP/HTTPS/FTP/FTPS downloads.
- Added a modern network-path replacement for the legacy PORT-cable command.
- Added a toggleable separate directory-navigation pane and live vertical/horizontal panel arrangement.
- Added reversible selected-files-only filtering and completed **Mark Newer, Hide Same Files** by applying that filter after comparison.
- Raised main-menu coverage to 135/135 command-bound leaves.

## Iteration 21 / version 0.5.1 change record

- Added Total Commander-compatible CRC32/SFV, MD5, and SHA-1 calculation, manifest creation, and verification while retaining SHA-256/SHA-512.
- Added MIME/Base64, UUE, and XXE encode/decode workflows with embedded safe-name restoration and regression tests.
- Upgraded **Volume Label…** from an information-only report to an editable volume-label workflow with refreshed drive information.
- Raised screenshot behavioral coverage to **56 Implemented**, **27 Partial**, and **0 Missing** actions.

## Iteration 22 / version 0.5.2 change record

- Added classic BinHex 4.0/HQX decoding with six-bit, run-length, fork-length and CRC validation plus safe embedded-name restoration.
- Added **Commands → Directory Hotlist** and changed `Ctrl+D` to the Total Commander workflow while retaining the existing favourite-directory UI for direct toggling.
- Added the screenshot's dedicated `*v5*` Show-menu preset.
- Added Total Commander aliases for Mark numpad operations, Show sorting/filtering, and `Alt+Left` history navigation.
- Raised screenshot behavioral coverage to **59 Implemented**, **24 Partial**, and **0 Missing** actions.

## Iteration 23 / version 0.5.3 change record

- Replaced the flat separate-tree child list with a recursively lazy, volume-rooted hierarchy that follows the active directory and does not traverse reparse points.
- Calculate Occupied Space now writes computed directory sizes into the active list and supports size sorting after calculation.
- Programs now recognizes standard Windows program/script extensions and Unix executable permission bits.
- Added the screenshot's Commands → Background Transfer Manager entry and a dedicated live active/finished transfer panel with cancellation controls.
- Raised main-menu coverage to **138/138** command-bound leaves and screenshot behavioral coverage to **62 Implemented**, **21 Partial**, and **0 Missing** actions.

## Iteration 24 / version 0.5.4 change record

- Added a dedicated **Unpack Specific Files** dialog with individual entry selection, select all/none, wildcard masks, safe destination selection, and background extraction.
- Extended the archive reader contract with bounded entry listing and selective extraction while preserving traversal, link, overwrite, quota, staging, progress, and rollback protections.
- Replaced the ZIP-only archive test with format-aware full-stream validation for every archive family supported by Riker Commander.
- Added regression coverage for archive listing, selective extraction, unknown-entry rollback, full-stream testing, and dialog mask selection.
- Kept main-menu coverage at **138/138** command-bound leaves and raised screenshot behavioral coverage to **64 Implemented**, **19 Partial**, and **0 Missing** actions.

## Iteration 25 / version 0.5.5 change record

- Added deterministic multi-rename ordering before counter assignment.
- Added persistent named multi-rename presets with bounded, atomic JSON storage.
- Added collision-safe undo for the most recent successful multi-rename batch, including rollback and post-rename destination validation.
- Routed **Show → Tree** and `Ctrl+F8` to the embedded recursive, lazily loaded directory tree.
- Kept main-menu coverage at **138/138** command-bound leaves and raised screenshot behavioral coverage to **66 Implemented**, **17 Partial**, and **0 Missing** actions.

## Iteration 26 / version 0.5.6 change record

- Replaced the report-only content comparison with a dedicated synchronized two-column comparer, bounded text editing, difference navigation, line transfer, atomic saves, and read-only hexadecimal binary comparison.
- Replaced the Synchronize Dirs prompt/report flow with a dedicated preview grid, selectable actions, filters, timestamp tolerance, optional streaming SHA-256 content comparison, conflicts, optional directional deletion propagation, and transactional file mutations.
- Routed Commands → CD Tree and `Alt+F10` to the recursive lazy embedded directory tree.
- Kept main-menu coverage at **138/138** command-bound leaves and raised screenshot behavioral coverage to **69 Implemented**, **14 Partial**, and **0 Missing** actions.
