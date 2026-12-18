# Total Commander menu compatibility tracker

Initial assessment and batch 1: 2026-12-09. Latest implementation update (batch 8): 2026-12-18.

## Scope and meaning of the ratings

This is a **compatibility assessment and implementation tracker**, not another command-binding checklist. It inventories the executable leaves in `MenuView.xaml`, including duplicate entry points and submenu actions. After hiding the duplicate Separate Tree entry, 137 leaves are visible; the historical S05 row remains documented as hidden. It compares their observable workflows with the Windows Total Commander 10.50-style reference already used by this project, supplemented by the references below. It does not claim coverage of every menu or feature in later Total Commander versions.

| Status | Meaning |
|---|---|
| Full | The inspected implementation supplies the named menu action's primary behavior, within the scope stated in its row, without an identified material gap. This is scoped functional compatibility, not certification of every Total Commander option, shortcut, filesystem edge case or integration. |
| Partial | A useful implementation exists, but options, interaction, supported inputs, integration or interoperability differ materially. The row identifies the remaining gap. |
| Not complete | A defining behavior of the named action is absent or replaced by an unrelated action. A command binding or a working substitute alone does not complete compatibility. |

**Important limitations:** the initial audit was source-only. Implementation batches have targeted unit and headless Avalonia regression evidence listed below; neither a live Total Commander comparison, mapped-share conversion on an actual network, real multi-monitor/DPI transitions nor printer/server integration was exercised. All ratings remain pending side-by-side runtime acceptance. Full ratings apply to ordinary local filesystem listings with the required files selected and, for OS-specific actions, Windows. Archive and remote contexts have the additional restrictions recorded below. About, license and help are product-adapted actions, not a requirement to reproduce Total Commander's identity or licensing.

The older trackers' **138/138 command-bound** and **83/83 implemented screenshot actions** measure wiring or availability of a usable path. They do **not** establish full Total Commander compatibility. Use this document for compatibility decisions and those trackers for historical implementation records.

### Current product scope (2026-12-10)

- Archive access is intentionally **read-only**. Browsing, reading/searching and extraction are in scope; archive add/modify/delete and pack-back are not requested now. Historical TC differences below are not an instruction to implement archive mutation.
- Remote-transfer enhancements are **deferred**. Existing remote features are retained, but this batch does not expand or certify them.
- The Help menu's external Total Commander website link is removed. **Help > Not yet implemented** opens an in-app, high-level list of remaining work; it explicitly states these scope exclusions.

## Summary

| Menu | Leaves | Full | Partial | Not complete |
|---|---:|---:|---:|---:|
| File (called Files in earlier trackers) | 49 | 18 | 28 | 3 |
| Mark | 16 | 12 | 4 | 0 |
| Commands | 18 | 11 | 7 | 0 |
| Net | 13 | 1 | 9 | 3 |
| Show | 22 | 16 | 6 | 0 |
| Configuration | 10 | 1 | 9 | 0 |
| Start | 3 | 0 | 3 | 0 |
| Help | 5 | 2 | 3 | 0 |
| **Total** | **136** | **61** | **70** | **5** |

Counts are menu leaves, not unique handlers. For example, both packer-configuration leaves use `ArchiveSettings`, and Compare Directories appears in two menus. Container headings and separators are excluded. Ellipses, accelerators and shortcut suffixes are omitted from table labels; submenu paths are retained. The route column identifies `MenuCommandIds` values unless it names a direct command property.

## Implementation progress - batch 1

Baseline: **37 Full / 90 Partial / 11 Not complete**. After batch 1: **49 / 82 / 7**. Twelve menu leaves were promoted after closing their scoped primary gaps; **89 leaves then retained compatibility differences**. This batch is not a claim of complete TC compatibility.

| State | Rows / area | Delivered behavior and evidence |
|---|---|---|
| Done | F30, F33 | Windows mapped paths resolve through `WNetGetUniversalNameW`; existing UNC and unmapped local paths remain valid. Native local/UNC tests and mocked mapped-path menu tests pass. Live mapped-share acceptance remains outstanding. |
| Done | F31-F32, F34, M13-M14 | All enabled built-in and provider columns export, including exact calculated directory sizes. Empty trailing cells are preserved. Export output shapes and 64-bit sizes are tested. |
| Done | F39 | F4/Edit uses a persisted editor executable in Settings > Editor, isolated file arguments, Windows Notepad fallback and an explicit configuration error elsewhere. Normal Open is unchanged. |
| Done | G05 | Save Position persists normal X/Y/size and maximized state; startup chooses the newest valid geometry snapshot and fits it to available monitor working areas. Parser, monitor-fitting and real headless Window restore/capture tests pass. |
| Done | M06, M08, M10 | Same-extension selection uses the tracked focused file; bulk mark actions save the previous marks for Restore; saved-list loading visibly restores marks through the grid-facing path. |
| Improved; still Partial | M01-M02, M16 | Group mark/unmark uses the grid-facing path and retains its source pane across prompts. Mark Newer awaits filtering before marking, ignores directories and older files, and no longer opens a report. Full TC filter/timestamp policies remain open. |
| Improved; still Partial | F41 | Shift+F5 asks for each destination name before any copies start; Cancel leaves the whole planned batch untouched. Existing/self/descendant destinations are rejected. Work runs off the UI thread; full mask/options/queue/transactional behavior remains open. |
| Safety / routing | Cross-cutting 3, 5 | Main menu, file shortcuts, View button and quick actions cannot silently operate on hidden local files behind a remote pane. Supported remote copy/create/delete/rename/refresh/parent actions dispatch remotely; unsupported actions fail explicitly. All four previously missing advertised shortcuts are wired. Reactive failures use the application's log/error banner rather than the fatal default handler. |

Verification: **118 view-model tests + 41 service tests + 25 headless UI tests passed**; solution build succeeded. See the validation section for selectors and limits. The F5/F6 destination-dialog follow-up is delivered in batch 2 below; native cut/paste and the seven Not complete rows remain open.

## Implementation progress - batch 2: everyday Copy / Move

Focus: the most frequently used local transfer workflows. Counts remain **49 Full / 82 Partial / 7 Not complete**: F40/F42 have substantial workflow improvements, but advanced TC options are still missing, so neither is prematurely promoted.

| State | Rows / area | Delivered behavior and evidence |
|---|---|---|
| Done within local scope | F40, F42 | F5/F6 default to the opposite directory and open one shared destination/Browse dialog. One item supports an explicit new name, including F6 rename within the source directory. Multiple items retain their names; folders recurse and preserve empty subfolders. Main-menu, default-key routes, bottom buttons and row context operations use the same workflow. |
| Done | Cancellation / pane safety | No transfer before confirmation; Cancel has no filesystem effects. Sources, source directory and chosen targets are captured before awaiting. Pane switches cannot retarget the transfer; original panes are checked again for archive/remote overlays. A late inactive-pane navigation completion no longer overwrites the active directory service. |
| Done | Validation / conflict safety | Inline errors reject missing sources/directories, invalid names, self/descendant transfers, filesystem roots, duplicate output names and file/directory replacement mismatches. Nested marked sources transfer only once. Exact destination maps run through the existing durable queue; overwrite/skip/rename prompts are retained. Real UI tests verify no silent overwrite and preserved sources after a skipped move. Incomplete queued work is explicitly reported, not success-shaped. |
| Improved; still Partial | Cursor / provider behavior | Basic operations use the actual focused item when there are no marks, excluding the parent entry. Full TC independent cursor/mark semantics remain open. Remote-download dispatch and archive/remote guards are preserved; clipboard and drag/drop retain their existing non-dialog workflows. |
| Still open | F40-F42, F47-F48 | TC wildcard rename masks and advanced transfer options; destination-directory creation; case-only F6 rename; provider-neutral upload/archive transfers; Shift+F5 queue unification; native external cut/move clipboard intent. No full TC compatibility claim. |

Verification: **196 view-model + 50 operation-service + 38 headless UI tests passed**; solution build succeeded. These are targeted selectors, including the previous everyday-feature regressions, not a full-suite or native-integration certification. See the validation section. The remaining-work descriptions in batches 1-2 are historical; batch 3 supersedes them below.

## Implementation progress - batch 3: local workflows and search

Focus: the user's four local-workflow priorities. Archives remain read-only and remote-transfer enhancements are deferred. Ratings are **52 Full / 79 Partial / 7 Not complete**: F47-F48 and M05 close their scoped primary gaps; 86 leaves retain differences, including intentionally excluded/deferred work.

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Done within Windows file-clipboard scope | F47-F48 | Native Preferred DropEffect distinguishes cut/move from copy, including incoming external payloads. Paste captures its destination, rejects unsafe/missing sources and clears only a successfully moved, unchanged cut payload. Headless backend tests do not certify a live Explorer round trip. |
| Delivered; still Partial for full TC parity | F40-F42 | F5/F6/Shift+F5 share destination/Browse/name-mask prompting and queued transfers. Missing folders require explicit confirmation; wildcard masks and persisted Ask/Skip/Overwrite/OverwriteIfOlder policies are available. Case-only file/directory rename uses a dedicated in-place temporary-name/rollback path rather than copy/delete. No complete TC option set, transactional batch rollback or cross-provider claim. |
| Done for ordinary local listings | Cursor / marks | Independent visible cursor; arrows/Home/End/Page navigation preserves marks; Insert toggles and advances; Space toggles; Shift navigation extends/shrinks ranges. Refresh preserves the cursor and surviving marks by path despite replacement node instances. Parent entries are never marked. Viewer/checksum/rename/basic actions use the cursor when no marks exist; Quick View follows it. |
| Improved; M01-M02 still Partial | Masks / selection policy | Group mark/unmark and custom filtering share `include;include|exclude;exclude` masks, `*`/`?`, case sensitivity and optional directory inclusion. Inversion is files-only by default; Shift+Num* includes directories. Saved TC filter definitions remain unsupported. |
| Delivered; F08 retains documented TC limits | F08, C02-C03 | Dedicated advanced search supports masks, streamed text, size/date/attribute filters and read-only ZIP/7z entries. Results can be viewed, located or shown in the captured source pane. Cancellation/skips/limits are explicit; nested archives, plugin search and legacy encodings remain differences. Commands Search is rated Full per accepted scope; separate-process startup isolates the process, opens at the captured path and requests the same advanced dialog. |
| Done | H05 | Help > Not yet implemented opens a high-level in-app backlog instead of the Total Commander website. Archive-read-only and deferred-remote scope is visible. |

## Implementation progress - batch 5: Properties

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial for full TC parity | F02 | Existing Windows filesystem paths now open the native shell Properties sheet (including Windows-provided tabs); virtual paths and non-Windows platforms retain the internal information dialog. The menu route still acts on the current item rather than providing a combined multi-selection sheet. Build succeeded; the three targeted properties-behavior tests passed. |

## Implementation progress - batch 6: Windows file association

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial for full TC parity | F03 | Associate With now opens the native Windows Open With dialog for the focused filesystem item, while unsupported/virtual paths retain the application-local chooser. Windows 10+ does not allow this API to change an extension's default app; users must change that in Windows Settings. The chooser opens one item at a time. Build succeeded and both routing/fallback regression tests passed. |

## Implementation progress - batch 7: internal association arguments

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial for full TC parity | F04-F05 | Internal association rules now optionally define semicolon-separated argv entries with `{file}`, `{name}`, and `{directory}` substitutions, plus `%commander_path%` and `%commander_drive%` in executable and argument templates. Each argument is passed separately through `ProcessStartInfo.ArgumentList`, not a command shell. Existing `wildcard|executable` rules retain their file-path argument behavior. Read/configuration errors are reported rather than silently switching workflows. Full TC parameter macros and association semantics remain unsupported. |

Validation evidence and remaining manual acceptance are recorded at the end of this document.

## File

Evidence: MENU, PANEL, OPS, CLIP, ARCHIVE, COMPARE, SYNC, RENAME, CHECKSUM, PRINT, VIEW, PROPERTIES, ASSOCIATIONS.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| F01 | Change Attributes | `ChangeAttributes` | Partial | Batch dialog independently sets, clears, or preserves R/H/S/A attributes; optionally changes creation, access and modified timestamps; and recursively processes descendants without following reparse points. Plugin attributes and the complete native TC attribute workflow remain unavailable. |
| F02 | Properties | `ShowProperties` | Partial | Existing Windows filesystem paths open the native shell Properties sheet, including available Windows security and shell-extension tabs. Virtual paths and non-Windows platforms use the internal information dialog; the menu route still targets the current item rather than combining multiple selections. |
| F03 | Associate With | `AssociateWindows` | Partial | Opens the native Windows Open With dialog for the focused filesystem item, allowing OS-level app selection. Windows 10+ prevents this API from changing extension defaults, so users must change defaults in Windows Settings; the dialog handles one item at a time. Unsupported/virtual paths fall back to the application-local chooser. |
| F04 | Associate With (Riker Commander only) | `OpenWith` | Partial | Executes the first matching ordered wildcard rule with an executable and optional shell-free argv templates (`{file}`, `{name}`, `{directory}`, `%commander_path%`, `%commander_drive%`); otherwise opens the application chooser. The editor is a separate menu item. Full Total Commander macro syntax, verbs and batch selection are unsupported. |
| F05 | Internal Associations (Riker Commander only) | `ConfigureInternalAssociations` | Partial | Ordered wildcard/executable editor supports portable `%commander_path%` and `%commander_drive%` macros in executable and argument templates. Full Total Commander verb definitions, remaining parameter macros, selection semantics and association-file interchange remain unsupported. |
| F06 | Calculate Occupied Space | `CalculateOccupiedSpace` | Partial | Calculates selected/current paths and populates directory sizes, but adds an external report and uses a bounded scan that skips links/inaccessible entries. |
| F07 | Show Occupied Space | `ShowOccupiedSpace` | Partial | Calculates visible entries and displays complete directory sizes in the active panel's Full view; incomplete scans produce a detailed warning report. Scanning is bounded, skips links/inaccessible entries, and does not continuously refresh changed directories. |
| F08 | Search | `FindFiles` | Partial | Advanced dialog supports include/exclude masks, streamed text, size/date/attribute filters, read-only ZIP/7z search, cancellation, results viewing/location and source-pane projection. Scan/preview limits and skipped entries are explicit. No nested-archive/plugin search, complete legacy syntax or general legacy-encoding support. |
| F09 | Compare By Content | `CompareContents` | Partial | Editable aligned text comparison and read-only hex exist. Limited to 8 MiB per file; lacks the reference's full comparison options and binary editing workflow. |
| F10 | Compare By Content (internal) | `CompareContentsInternal` | Partial | Same handler/dialog as F09; no distinct configurable external-versus-internal comparison path. Same size and editing limits. |
| F11 | Synchronize Dirs | `SynchronizeDirectories` | Partial | Local recursive preview supports directions, masks, deletion propagation, staged actions and optional streaming SHA-256 content comparison. Archive/FTP synchronization, expanded selection and other native TC options remain unavailable. |
| F12 | Multi-Rename Tool | `MultiRename` | Partial | Preview, counters, regex, sorting, presets and last-batch undo exist. Token parser handles a subset of TC masks; no full plugin-field/token language or external-editor name-list workflow. |
| F13 | Pack > Pack | `Pack` | Partial | Creates supported archives through a path/type dialog. Cannot update an existing archive from that dialog and exposes no password, compression-level or multi-volume options. |
| F14 | Pack > Unpack Specific Files | `Extract` | Partial | Destination picker plus per-entry/mask selection exists. Supported-format/quota boundaries remain; no archive-password prompt or full TC extraction options. |
| F15 | Pack > Test Archive(s) | `TestArchives` | Partial | Streams supported archives and reports results. The supported archive family list is narrower; no encrypted-archive password interaction or WCX packer support. |
| F16 | Pack > Open Self-Extracting Archive | `OpenSelfExtractingArchive` | Partial | Extracts ZIP-compatible SFX content to a temporary directory, navigates there and opens a report. Not non-extracting archive-pane navigation; no general SFX-format support. |
| F17 | Pack > Configure ZIP Packer | `ArchiveSettings` | Not complete | Opens general settings (General, Appearance, Terminal, Icons and Editor), not ZIP packer configuration. |
| F18 | Pack > Configure Other Packers | `ArchiveSettings` | Not complete | Same general-settings route as F17. No external packer selection/configuration surface. |
| F19 | Split/Combine > Split File | `SplitFile` | Partial | Splits one file into numbered parts with B/KB/KiB/MB/MiB/GB/GiB sizes, enforces the supported 999-part range, refuses existing numbered outputs, and stages parts before publication. Native TC size presets and companion CRC workflow remain unavailable. |
| F20 | Split/Combine > Combine Files | `CombineFiles` | Partial | Requires the first `.001` part, detects missing parts when later numbered parts exist, and stages output before publishing. No expected-part count/CRC validation or TC destination/workflow options. |
| F21 | Encode/Decode > Encode File (MIME,UUE,XXE) | `EncodeFile` | Partial | Implements the named codecs for the first selected file. Whole-file buffering and fixed sibling-output workflow replace a complete destination/batch interaction. |
| F22 | Encode/Decode > Decode File (MIME,UUE,XXE,BinHex) | `DecodeFile` | Partial | Named decoders exist; BinHex writes the data fork only. One-file, buffered, prompt/report workflow rather than full transfer-file handling. |
| F23 | Checksums > Create Checksum File(s) | `CreateChecksums` | Partial | CRC32/SFV, MD5 and SHA manifests are supported; selected directories can contribute direct or recursively contained files with reparse points skipped. Scan bounds and skipped entries are surfaced, and manifest creation refuses incomplete scans. Full TC manifest options and directory-picker workflows remain absent. |
| F24 | Checksums > Verify Checksums | `VerifyChecksums` | Full | Opens directly in verification mode and starts verifying every selected supported manifest. Results report verified, mismatched, missing, and rejected entries. Existing SFV/MD5/SHA support and safe path validation apply. |
| F25 | Print > Print Directory Listing | `PrintDirectory` | Partial | Dedicated listing preview/printer chooser exists. Fixed listing layout and Windows shell printing do not supply all TC formatting/job options. |
| F26 | Print > Print Directory Listing With Subdirectories | `PrintDirectoryRecursive` | Partial | Recursive listing is bounded and link-safe. Same formatting/native-print differences as F25; not an unrestricted TC recursive print workflow. |
| F27 | Print > Print File | `PrintFile` | Partial | First selected file prints through its registered application. Windows paper/orientation use driver configuration rather than the dialog's portable controls. |
| F28 | Copy Names > Copy File Name To Clipboard | `CopyName` | Full | Copies selected local entry names as text, with current-node fallback. This rating is for plain name export, not shell file objects. |
| F29 | Copy Names > Copy Path And File Name To Clipboard | `CopyFullPath` | Full | Copies selected local absolute paths as text. |
| F30 | Copy Names > Copy Network Path And File Name To Clipboard | `CopyNetworkPath` | Full | Resolves Windows mapped-drive paths to UNC with the native network provider API. Existing UNC and unmapped local paths are preserved; provider failures surface explicitly. Live mapped-server acceptance remains pending. |
| F31 | Copy Names > Copy File Name And All Columns To Clipboard | `CopyNameColumns` | Full | Exports enabled extension/size/date/comment and all four provider slots; includes calculated directory byte sizes and preserves empty trailing cells. Scoped to the currently enabled columns. |
| F32 | Copy Names > Copy Path, File Name And All Columns To Clipboard | `CopyFullPathColumns` | Full | Same complete enabled-column export as F31, with full paths. |
| F33 | Copy Names > Copy Network Path, File Name And All Columns To Clipboard | `CopyNetworkPathColumns` | Full | Combines F30's UNC conversion with F31's enabled-column export. |
| F34 | Copy Names > Save File Name And All Columns To File | `SaveNameColumns` | Full | Saves the same enabled built-in/provider columns and calculated directory sizes as F31 through a file picker. |
| F35 | Copy Names > Copy Source Path To Clipboard | `CopySourcePath` | Full | Copies the active pane's local directory or remote location, as appropriate. |
| F36 | Copy Names > Copy Target Path To Clipboard | `CopyTargetPath` | Full | Copies the opposite pane's local directory or remote location, as appropriate. |
| F37 | Basic File Operations > View | `View` | Partial | Paged text/hex viewer with search and a limited encoding list. Not TC Lister's complete format, plugin and multi-file navigation surface. |
| F38 | Basic File Operations > View (without plugins) | `View` | Partial | Identical route to F37; there is no distinct plugin-bypass input or normal-viewer plugin path to contrast with it. Base viewer limitations remain. |
| F39 | Basic File Operations > Edit | `Edit` | Full | Explicit executable configured in Settings > Editor and persisted separately from file associations; Windows Notepad fallback, otherwise configuration required. Each existing selected file is passed as one isolated argument; folders are ignored. Normal Open remains unchanged. |
| F40 | Basic File Operations > Copy | `Copy` | Partial | Shared destination/Browse/name-mask dialog, explicitly confirmed destination creation, recursive/empty-folder copy and durable queue with persisted conflict policy. Captured panes/paths and physical-path validation protect transfers. Full TC option set and unified provider transfers remain outside this rating. |
| F41 | Basic File Operations > Copy (in same panel) | `CopySamePanel` | Partial | Shift+F5 uses the same dialog/masks/options and durable queue, defaulting to the source directory; Cancel has no effects. Full TC options and transactional batch rollback remain unsupported. |
| F42 | Basic File Operations > Rename/Move | `Move` | Partial | Shared F5/F6 workflow supports masks, confirmed destination creation and case-only file/directory rename through a temporary name with rollback. Queued move conflicts preserve skipped/failed sources. Full TC options, batch rollback and provider-neutral movement remain differences. |
| F43 | Basic File Operations > Rename In Place | `RenameInline` | Full | Enters inline editing for the selected local node and commits through the node rename behavior. Keyboard coverage is a separate open issue below. |
| F44 | Basic File Operations > New Directory | `NewDirectory` | Full | Prompts for a directory name, validates destination nonexistence and creates it in the active local directory. Advanced TC creation syntax is outside this rating. |
| F45 | Basic File Operations > Delete | `Delete` | Full | Confirms and trashes the active local selection. This rating covers the normal trash action, not permanent-delete modifiers or remote deletion. |
| F46 | Basic File Operations > Copy To Clipboard | `CopyClipboard` | Full | Publishes selected local files through the platform file clipboard. Cut/move intent is assessed separately. |
| F47 | Basic File Operations > Cut To Clipboard | `CutClipboard` | Full | Publishes platform files with Windows Preferred DropEffect Move, not a process-local cut list; Copy explicitly publishes Copy. Scoped to ordinary local files/directories. Native Explorer acceptance remains manual. |
| F48 | Basic File Operations > Paste From Clipboard | `PasteClipboard` | Full | Interprets incoming Windows move/copy intent and uses the captured local destination. Unsafe/missing inputs fail explicitly; incomplete moves retain cut data; success clears only the unchanged payload. Headless raw-format, stale-payload and real-filesystem tests cover the supported local flow; no remote clipboard claim. |
| F49 | Exit | `ExitCommand` | Full | Invokes application close. This rating does not certify in-flight transfer shutdown/recovery semantics. |

## Mark

Evidence: MENU, PANEL, GRID, COMPARE.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| M01 | Select Group | `SelectGroup` | Full | TC whitespace-separated include/exclude masks plus semicolon compatibility; Num+ defaults to files, Shift+Num+ includes directories, and case sensitivity is selectable. Visible marks update through `SetSelectedPaths` and previous selection is restorable. |
| M02 | Unselect Group | `UnselectGroup` | Full | Same mask and case behavior as M01; Num− defaults to files and folders while Shift+Num− limits unmarking to files. Visible marks update synchronously and prior selection is restorable. |
| M03 | Select All | `SelectAll` | Full | Selects all eligible visible entries through selection events, excluding the parent entry. Scoped to this all-entry action; configurable TC directory-selection policies are not claimed. |
| M04 | Unselect All | `UnselectAll` | Full | Clears current visible marks through the grid-facing selection events. |
| M05 | Invert Selection | `InvertSelection` | Full | Num* inverts visible file marks without changing folder marks; Shift+Num* explicitly includes directories. Parent entry is excluded and previous marks remain restorable. Scoped to local visible entries. |
| M06 | Select All With Same Extension | `SelectByExtension` | Full | Uses the tracked focused local file before marked-file fallback, not the current-directory model. Adds same-extension file marks case-insensitively while retaining other marks; focused-file-versus-first-mark behavior is UI-tested. |
| M07 | Save Selection | `SaveSelection` | Full | Stores an explicit in-memory snapshot for the current pane, for subsequent Restore Selection. A later bulk marking action records its own preceding selection. |
| M08 | Restore Selection | `RestoreSelection` | Full | Restores available paths from the saved/previous mark snapshot. Bulk select, clear, invert, extension, group/load and comparison actions capture prior marks automatically. Scoped to local bulk-selection history, not every TC file-operation history rule. |
| M09 | Save Selection To File | `SaveSelectionToFile` | Full | Exports selected non-parent absolute paths as UTF-8 through a save picker. This is plain text selection-list compatibility. |
| M10 | Load Selection From File | `LoadSelectionFromFile` | Full | Parses absolute, relative and quoted paths and replaces eligible marks through `SetSelectedPaths`; missing entries are ignored. A headless UI test verifies the exact saved-list route updates the visible grid. |
| M11 | Copy Selected Names To Clipboard | `CopySelectedNames` | Full | Plain text selected-name export, equivalent to F28. |
| M12 | Copy Names With Path To Clipboard | `CopyFullPath` | Full | Plain text absolute-path export, equivalent to F29. |
| M13 | Copy To Clipboard With All Details | `CopyNameColumns` | Full | Same complete enabled-column and calculated-directory-size export as F31. |
| M14 | Copy To Clipboard With Path+Details | `CopyFullPathColumns` | Full | Same complete enabled-column and calculated-directory-size export as F32. |
| M15 | Compare Directories | `CompareDirectories` | Partial | Marks missing/name-or-size-different files in both local listings; exact byte sizes and optional case sensitivity are supported. Dates and content are ignored. Remote and virtual listings remain unsupported. |
| M16 | Mark Newer, Hide Same Files | `MarkNewerDifferent` | Partial | Both local listings hide files matching by case-insensitive name, size, and modification timestamp. Differing files remain visible; only the newer side and files missing from the opposite pane are marked. Selection history is preserved across each reversible filter. Remote and virtual listings remain unsupported. |

## Commands

Evidence: MENU, PANEL, TREE, OPS, SYNC, SESSION.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| C01 | CD Tree | `DirectoryTree` | Hidden | Removed from Commands because Show → Tree already provides the tree view; the redundant Alt+F10 shortcut is removed. |
| C02 | Search | `FindFiles` | Full | Opens the integrated advanced-search workflow from the active panel. |
| C03 | Search In Separate Process | `SearchSeparateProcess` | Full | Starts an isolated process beside the existing instance, opens at the captured directory, and launches the accepted integrated advanced-search workflow on startup. |
| C04 | System Information | `SystemInformation` | Full | Reports app/version, OS/runtime/architecture, process memory, active/inactive panel paths, and mounted-volume labels, formats, capacities, and free space. |
| C05 | Volume Label | `VolumeInformation` | Full | Prompts for a Windows label, supports clearing it, refreshes volume details, and reports unsupported label changes on other platforms. |
| C06 | Open Command Prompt Window | `OpenTerminal` | Full | Opens the configured terminal in the active local directory. |
| C07 | Branch View (With Subdirs) | `BranchView` | Partial | Toggles a clean recursive listing and clears selected/program filters and regex state. It still reuses search-state machinery and lacks TC-specific path-selection behavior across archive and remote listings. |
| C08 | Open Desktop Folder | `OpenDesktopFolder` | Full | Navigates to the platform's existing Desktop directory. |
| C09 | Background Transfer Manager | `BackgroundTransferManager` | Partial | Durable local copy/move queue has pause/resume/cancel/order controls. Remote transfers are separate single-file operations; resume restarts from safe file boundaries, not byte offsets. |
| C10 | Directory History > Go Back | `GoBack` | Full | Navigates the active tab's directory history backward. A complete selectable TC history popup is not provided by this leaf. |
| C11 | Directory History > Go Forward | `GoForward` | Full | Navigates the active tab's directory history forward. |
| C12 | Go To Parent Directory | `GoParent` | Full | Navigates the active local listing to its parent when available. |
| C13 | Go To Root Directory | `GoRoot` | Full | Navigates to the local path root. |
| C14 | Source<->Target | `SwapPanels` | Partial | Swaps directory strings only, not the complete pane state: tabs, view modes, marks and virtual/remote/archive context are not exchanged. |
| C15 | Target=Source | `EqualizePanels` | Full | Sets the opposite local directory to the active local directory. Virtual/remote contexts are excluded from this rating. |
| C16 | Synchronize Dirs | `SynchronizeDirectories` | Partial | Local recursive preview now supports optional streaming SHA-256 content comparison in addition to size/time checks. Archive/FTP synchronization and remaining native options are unavailable. |
| C17 | Directory Hotlist | `DirectoryHotlist` | Partial | Navigable chooser supports opening a saved path, adding the captured current directory, and removing a selected path. Entries remain unnamed flat paths; hierarchical folders, per-entry parameters/commands, and an editor for assigning display names are not implemented. |
| C18 | Compare Directories | `CompareDirectories` | Partial | Now supports filename, exact size, and last-modified-time comparisons, with optional case-sensitive names. Limited to local, listed files; no tolerance control, recursive compare, folder metadata, or content comparison. |
| C19 | Edit Comments | `EditComments` | Partial | Integrated per-selected-file `descript.ion` comment editing, removal by blank input, atomic sidecar replacement, and panel refresh. Still lacks a navigable multi-file comment editor and comment support beyond the sidecar format. |

## Net

Evidence: MENU, REMOTE, NETWORK, PORT.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| N01 | Network Connections | `NetworkConnections` | Partial | Integrated mounted/mapped-resource manager supports connect/disconnect/browse. It is not a full Windows Network Neighborhood/server/share discovery workflow. |
| N02 | Disconnect Network Drives | `UnmapNetworkDrive` | Partial | Prompts for a drive letter and invokes `net use /delete`. No native connection-selection dialog; Windows-only route. |
| N03 | Share Current Directory | `ShareDirectory` | Partial | Creates a basic named share through `net share`. No share-permissions/security/advanced-sharing UI; Windows-only route. |
| N04 | Unshare Directory | `UnshareDirectory` | Partial | Prompts for a share name and invokes share deletion. No integrated share chooser/property workflow. |
| N05 | Show Admin Shares | `ShowAdminShares` | Not complete | Reports this machine's `net share` output. TC's action enables access/display of administrative shares on network servers; local inventory is not that behavior. |
| N06 | FTP Connect | `ConnectFtp` | Partial | Managed FTP/FTPS/SFTP browsing and single-file mutation/transfer exist in one primary pane. Supported menu/basic-button actions now route remotely and unsupported local actions are rejected instead of touching hidden files. No recursive/batch/resumed transfer, complete FTP options, universal provider-neutral commands or two independent simultaneous remote sessions. |
| N07 | FTP New Connection | `NewFtpConnection` | Partial | Visual profile manager supports name/URI/user and pinned SFTP keys. No full FTP profile options such as proxies, connection modes, transfer settings or TC profile interchange; passwords are intentionally session-only. |
| N08 | FTP Disconnect | `DisconnectFtp` | Full | Closes the current managed session, disposes its remote panel, clears in-memory credentials and restores the local pane. Scoped to the single supported session. |
| N09 | FTP Show Hidden Files | `ToggleFtpHiddenFiles` | Partial | Re-filters already retrieved dot-prefixed entries. Does not request hidden server entries with a changed listing strategy; cannot reveal entries the server omitted. |
| N10 | FTP Download From List | `FtpDownloadFromList` | Partial | Sequential URL-list download with same-origin credentials, staged files and result report. No integrated TC background/resume/batch-download workflow or list-format interoperability proof. |
| N11 | PORT Connection To Other PC | `PortConnection` | Not complete | A working Riker-only authenticated TCP peer protocol exists. It is not Total Commander's PORT/parallel-cable protocol and cannot be considered TC peer interoperability. |
| N12 | Connect Network Drive | `MapNetworkDrive` | Partial | Prompts for `drive` and UNC path, then invokes persistent `net use`. No native credentials/reconnect-options dialog; Windows-only route. |
| N13 | Send Files By E-mail | `SendEmail` | Not complete | Opens `mailto:` with file paths in the message body. It does not attach selected files. |

## Show

Evidence: PANEL, GRID, TREE, PREVIEW, COLUMNS, SORT, MENU.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| S01 | Brief | `BriefView` | Partial | Hides detail columns in the existing single-column filename grid. Does not implement TC's multi-column brief layout. |
| S02 | Full | `FullView` | Full | Restores local name/extension/size/date columns. This rating is for the standard detailed local listing. |
| S03 | Comments | `CommentsView` | Full | Shows parsed local `descript.ion` descriptions in a comment column. Editing and description preservation are separate partial workflows. |
| S04 | Tree | `TreeView` | Full (product-scoped) | Toggles the implemented shared directory-tree panel. The separate duplicate menu entry is hidden; the existing Ctrl+Shift+F8 shortcut remains an alias for Tree. |
| S05 | Separate Tree | `SeparateTree` | Hidden | Duplicate entry for the same shared directory-tree panel; removed from the Show menu. |
| S06 | Quick View Panel | `QuickView` | Partial | Opposite-pane text/hex/image/modern-document preview plus executable providers. No WLX binary-plugin compatibility or complete TC preview/rendering options. |
| S07 | Thumbnail View | `ThumbnailsView` | Partial | Enlarges file rows and decodes images/provider thumbnails with limits/cache. Retains the row grid, not a TC-style thumbnail tile grid or TC plugin ecosystem. |
| S08 | New Folder Tab | `NewFolderTab` | Full | Creates a folder tab at the current local directory. This does not certify all TC tab-locking/persistence options. |
| S09 | Vertical Arrangement | `VerticalArrangement` | Full | Reflows the two live panes into the alternate arrangement without rebuilding their view models. |
| S10 | Custom Columns Mode | `CustomColumns` | Partial | Comma-separated field prompt, four built-ins and up to four executable-provider fields. No TC column-set editor, full formatting or WDX binary fields. |
| S11 | Custom View Modes | `CustomViewModes` | Partial | Named built-in-column layouts and ordered directory masks exist. No complete TC view-mode/filter/sort/tab-color option model or config interchange. |
| S12 | All Files | `ShowAllFiles` | Full | Clears the pane's temporary path/search filters and returns to a normal nonrecursive listing. |
| S13 | Programs | `ShowPrograms` | Full (product-scoped) | Applies a live, current-directory filter that retains directories and platform-executable files; refreshes and filesystem changes keep the filter active until All Files is selected. |
| S14 | *v5* | `ShowV5Preset` | Full | Applies the literal case-insensitive current-directory name preset. This preset is user-specific, not a universal TC feature. |
| S15 | Custom | `CustomFilter` | Partial | Prompts for shared wildcard include/exclude masks, then filters the captured local pane. Saved TC filter definitions and plugin conditions remain unsupported. |
| S16 | Only Selected Files | `ShowSelectedFilesOnly` | Full | Snapshots marked paths into the active local listing's reversible visibility filter. |
| S17 | Name | `SortName` | Full (product-scoped) | Sorts filenames naturally by numeric runs using the current culture, with deterministic case tie-breaking. |
| S18 | Extension | `SortExtension` | Full (product-scoped) | Sorts extensions case-insensitively using the current culture, then filenames naturally as a secondary key. |
| S19 | Size | `SortSize` | Full | Sorts local files by exact numeric byte size and calculated directory sizes when available. Configurable tie-breaking is not included in this scoped rating. |
| S20 | Time | `SortDate` | Full | Sorts local entries by modification time. Additional timestamp-column selection is outside this action's scope. |
| S21 | Unsorted | `SortUnsorted` | Full | Removes within-type sorting and retains enumeration order, with the existing directory-first grouping. |
| S22 | Reversed Order | `ReverseSort` | Full | Reverses the active sort direction. |
| S23 | Reread Source | `Refresh` | Full | Reloads the active local listing or dispatches to the active remote panel's refresh command. |

## Configuration

Evidence: MENU, SETTINGS, SESSION, CUSTOMIZATION.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| G01 | Options | `OpenSettingsCommand` | Partial | General/Appearance/Terminal/Icons/Editor settings, not the breadth of TC configuration categories. |
| G02 | Button Bar | `ConfigureButtonBar` | Partial | Opens a `label`/shell-command registry externally; buttons load at startup. No visual button editor, icon/parameter macros, drag/drop configuration or BAR compatibility. |
| G03 | Change Main Menu | `ConfigureMainMenu` | Partial | Edits startup command-visibility overrides. No complete menu layout/command editor or MNU compatibility. |
| G04 | Edit Settings Files Directly | `EditSettingsFiles` | Partial | Opens the configuration directory, not the actual settings files in editors. No TC INI interchange is provided. |
| G05 | Save Position | `SavePosition` | Full | Persists normal window X/Y/width/height and maximized state separately from directory keys. Startup restores the newest valid geometry and fits it to available monitor working areas/scaling; invalid geometry is logged. Actual desktop monitor-transition acceptance remains pending. |
| G06 | Save Settings | `SaveSettings` | Partial | Saves directories, panel view enums, window geometry and FTP-hidden state. Omits full custom-column sets and a comprehensive TC-equivalent session/config snapshot. |
| G07 | Layout / Display Options | `OpenSettingsCommand` | Partial | Same generic settings dialog as G01; no dedicated comprehensive layout page is selected. |
| G08 | Configure Hotkeys | `ConfigureHotkeys` | Partial | Text gesture-to-command registry loaded at startup. No interactive conflict/editor workflow or TC key/command configuration compatibility. |
| G09 | Configure Plugins | `ConfigurePlugins` | Partial | Opens the portable executable-provider registry. No WCX/WFX/WLX/WDX binary plugin loading or TC plugin install/config workflow. |
| G10 | Settings | `OpenSettingsCommand` | Partial | Duplicate general-settings entry, with the same scope as G01. |

## Start

Evidence: MENU, CUSTOMIZATION.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| T01 | User Commands | `RunUserCommand` | Partial | Prompts for a name from `user-commands.txt` and runs it through a shell. No dynamically populated named command menu, TC placeholders, parameter prompt model or command-file interchange. |
| T02 | Edit Start Menu | `EditStartMenu` | Partial | Opens the plain-text command registry externally. No integrated Start-menu editor with command, parameter, icon and shortcut fields. |
| T03 | Change Start Menu | `ChangeStartMenu` | Partial | Same handler as T02; no separate menu-selection/reconfiguration behavior. |

## Help

Evidence: MENU, CUSTOMIZATION, SETTINGS.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| H01 | Contents / Help | `Help` | Partial | Opens the configured repository's README in a browser. No integrated/context-sensitive help; the shipped repository URL still points to the upstream Camelot project. |
| H02 | Keyboard Shortcuts | `KeyboardShortcuts` | Partial | Writes a hard-coded subset to an external report, not a complete reference generated from live/default/custom bindings. |
| H03 | About | `AboutCommand` | Full | Opens the application's own About dialog, the appropriate product-adapted action. Does not imply TC identity or registration compatibility. |
| H04 | Registration / License Information | `License` | Partial | Opens the configured repository's LICENSE URL. No dedicated local product-license view; shipped repository target is upstream Camelot. TC registration is intentionally not an application feature. |
| H05 | Not yet implemented | `NotYetImplemented` | Full | Opens a scrollable in-app high-level backlog, with read-only archive and deferred remote scope explicitly stated. Replaces the removed external Total Commander website link at the user's request. |

## Cross-cutting compatibility gaps

These restrictions apply even where a simple local menu action is rated Full.

1. **Ordinary local cursor/mark behavior is independent.** A visible focused-node cursor drives keyboard movement, Quick View and no-mark operation fallbacks; arrows preserve marks, Insert/Space toggle them and Shift navigation selects ranges. The parent cannot be marked. Full virtual/archive/remote cursor equivalence and every TC mouse/keyboard option are not certified.
2. **The identified menu-to-grid mark synchronization gaps are fixed.** Group, load-selection, directory comparison and Mark Newer now use `SetSelectedPaths`; filtered marking waits for list replacement. Direct arbitrary collection mutation is still not a public reverse-to-grid contract. Targeted UI tests cover the supported paths and pane-switch preservation.
3. **Remote command safety is improved, not full provider parity.** Supported copy/create/delete/rename/refresh/parent menu actions dispatch to the one remote panel. Main file shortcuts, View/basic-operation buttons and quick actions route safely or reject unsupported operations; they do not silently act on hidden local files. Batch operations, native remote clipboard handling, two remote sessions and full navigation/tab/provider equivalence remain open. Local-to-remote copying still requires explicit upload controls.
4. **Archive mode is intentionally read-only and disables the whole main menu while active.** ZIP/7z folder-like browsing and extraction exist, but editing, packing back, arbitrary file operations and normal menu availability inside archives do not match TC. Even Exit/Help/menu-based pane commands are covered by the whole-menu enabled-state gate.
5. **The four identified advertised shortcut gaps are fixed.** `Shift+F6`, `Shift+Alt+F3`, `Alt+Shift+F9` and `Alt+F2` now have tested default route bindings. Window F2/F9/F10/F11 retain application-specific mappings. Complete physical-key/custom-override and remote/archive acceptance is still required; route tests do not certify every OS keyboard interaction.
6. **No complete TC plugin/config/protocol interchange is established.** Executable preview/thumbnail/content providers are a useful independent contract, not binary TC plugins. Riker's text/JSON registries are not TC INI/BAR/MNU/user-command files. The PORT transport is Riker-specific.
7. **OS shell integration is still narrower despite native clipboard intent.** Configurable Edit, mapped-path UNC conversion and Windows move/copy drop effects exist. Native property sheets, default-association changes, email attachments and network-administration integration remain differences. External Explorer clipboard exchange is manual acceptance; Windows administration is not Linux/macOS parity.
8. **Operational safety and limits are separate acceptance criteria.** Bounded archive/preview scans are deliberate safeguards, not bugs to remove. Split/combine completeness, skipped sync entries, overwrite/confirmation behavior, cancellation, Unicode filenames and external integration must be validated before claiming production-level parity. This is not a security audit.

## Remaining completion order

| Priority | Work item | Tracker rows | Acceptance target |
|---|---|---|---|
| 1 | Remaining defining local actions | F03, N05, N13, S04 | Native default associations, server administrative shares, actual email attachments and true in-pane tree mode. Archive packer settings and remote interoperability are not current implementation priorities. |
| 2 | Comparison, synchronization, viewer and multi-rename depth | F09-F12, M15-M16, F37-F38 | By-content synchronization, richer compare/view formats and full rename tokens. Retain the requested explicit size/name directory-comparison mode. |
| 3 | Search/filter and layout refinements | F08, M01-M02, S01, S10-S11, S15, S17-S18 | Saved filter definitions, additional encodings/plugin search and richer layouts. Independent local cursor, include/exclude masks and usable advanced search are delivered. |
| 4 | Configuration and supporting dialogs | F01-F02, F19-F27, C01, C04-C05, C17, G01-G10, T01-T03, H01-H04 | Visual customization, richer properties/attributes, split/combine validation, print options and integrated help. |
| Acceptance | Native integration and remaining transfer options | F40-F42, F47-F48; cross-cutting 7-8 | Live Explorer round trips, separate-process search, large-volume transfers and side-by-side TC acceptance. Core local masks/folder creation/case-only rename/clipboard intent/Shift+F5 queue are delivered, not a complete TC option set. |
| Deferred / excluded | Remote enhancements and archive mutation | F13, F17-F18, N06-N11; cross-cutting 3-4 | Keep existing remote behavior; no new remote-transfer work now. Archives are read-only: add/modify/delete/pack-back are intentionally out of scope. |

Implementation is underway at the user's request; only the progress table and updated rows describe delivered work. The rest remains an explicit backlog. Some items are deliberate product differences; a product decision is needed before claiming legacy protocol, plugin ABI or configuration-format interchange.

## Source evidence index

Paths are relative to the repository root. Method names are provided so the evidence remains findable after line-number changes.

| Key | Inspected implementation |
|---|---|
| MENU | `src\RikerCommander\Views\Main\MenuView.xaml`; `src\RikerCommander.ViewModels\Implementations\Menu\MenuViewModel.cs`: `ExecuteMenuCommandAsync`, `BuildNamesText`, `SelectGroupAsync`, `LoadSelectionFromFileAsync`, `ComparePanelFilesAsync`, `MarkNewerFilesAsync`, `TryExecuteRemoteCommandAsync`, `ChangeAttributesAsync`, `SplitFileAsync`, `CombineFilesAsync`, `SendSelectedFilesByEmail`, network/configuration/report helpers. |
| PANEL | `src\RikerCommander.ViewModels\Implementations\MainWindow\FilePanels\FilesPanelViewModel.cs`: selection methods, `Activate`/`Deactivate`, `SetViewMode`, filtering, `LoadDirectoryViewModel`, `LoadComment`, checksum/viewer launch. `SearchViewModel.cs`: substring, regex and shared include/exclude mask specifications; `src\RikerCommander.Services.Abstractions\FileNameFilter.cs`. |
| GRID | `src\RikerCommander\Views\Main\FilesPanelView.xaml` and `.xaml.cs`: single DataGrid layout, `ViewModelOnSelectionAdded`, `ViewModelOnSelectionRemoved`, `OnDataGridSelectionChanged`. |
| OPS | `src\RikerCommander.ViewModels\Implementations\MainWindow\Operations\OperationsViewModel.cs` and `TopOperationsViewModel.cs`: remote dispatch/local guards and focused fallback; `Services\Implementations\FileTransferWorkflow.cs`: shared captured-pane transfer prompting; `Implementations\Dialogs\FileTransferDialogViewModel.cs`: destination/name validation; `src\RikerCommander\Views\Dialogs\FileTransferDialog.xaml`; `src\RikerCommander.Services.Operations\OperationsService.cs`: queued list/dictionary copy/move; `Services\Implementations\FilesOperationsMediator.cs`: active-directory synchronization; `src\RikerCommander.Services\TextEditorService.cs`: editor launch; `Implementations\Settings\EditorSettingsViewModel.cs`; `CreateDirectoryDialogViewModel.cs`; `FileSystemNodeViewModelBase.cs`. |
| CLIP | `src\RikerCommander.ViewModels\Implementations\MainWindow\FilePanels\ClipboardOperationsViewModel.cs`; `src\RikerCommander.Services.Windows\WindowsClipboardOperationsService.cs`; `src\RikerCommander.Avalonia\Implementations\ClipboardService.cs`: file payload/drop effects and stale-payload protection; `src\RikerCommander.Services.Abstractions\Operations\ClipboardTransferValidator.cs`: transfer validation. |
| SEARCH | `src\RikerCommander.Services.Archives\AdvancedSearch\AdvancedSearchService.cs`; `src\RikerCommander.ViewModels\Implementations\Dialogs\FindFilesDialogViewModel.cs`; `Services\Implementations\FileSearchWorkflow.cs`; `src\RikerCommander\Views\Dialogs\FindFilesDialog.xaml`: criteria, bounded streaming/archive search and result actions. |
| ARCHIVE | `src\RikerCommander.ViewModels\Implementations\MainWindow\Operations\TopOperationsViewModel.cs`; `Implementations\Dialogs\CreateArchiveDialogViewModel.cs`; `src\RikerCommander.Services.Abstractions\Models\Enums\ArchiveType.cs`; MENU's `OpenSelfExtractingArchiveAsync` and `TestArchivesAsync`; `Services\Implementations\FileSystemNodeFacade.cs`: `OpenArchiveAsync`. |
| COMPARE | `src\RikerCommander.ViewModels\Implementations\Dialogs\ContentCompareDialogViewModel.cs`; `CompareDirectoriesDialogViewModel.cs`; `Results\CompareDirectoriesDialogResult.cs`; MENU comparison handlers. |
| SYNC | `src\RikerCommander.ViewModels\Implementations\Dialogs\DirectorySynchronizationDialogViewModel.cs`; `DirectorySynchronizationPlanner.cs`: recursive file snapshots, length/time decisions and directional staged operations. |
| RENAME | `src\RikerCommander.ViewModels\Implementations\Dialogs\MultiRenameDialogViewModel.cs`; `src\RikerCommander.Services\MultiRenameService.cs`: subset token expansion in `BuildPreview`, preview/apply/undo and preset integration. |
| CHECKSUM | `src\RikerCommander.ViewModels\Implementations\Dialogs\ChecksumDialogViewModel.cs`; PANEL's `ShowChecksumDialogAsync`. |
| PRINT | `src\RikerCommander.ViewModels\Implementations\Dialogs\PrintDialogViewModel.cs`: `PreparePreview`, `PlatformLayoutNote`, `PrintAsync`. |
| VIEW | `src\RikerCommander.ViewModels\Implementations\Dialogs\FileViewerDialogViewModel.cs`: text/hex modes, encoding list, paging and search. |
| PROPERTIES | `src\RikerCommander.ViewModels\Implementations\Behaviors\FilePropertiesBehavior.cs`, `DirectoryPropertiesBehavior.cs`, and `Services\Interfaces\IShellPropertiesService.cs`; `src\RikerCommander.ViewModels.Windows\ShellIcons\WindowsShellPropertiesService.cs`: native Windows shell Properties verb; `Implementations\Dialogs\Properties\FileInformationDialogViewModel.cs`: virtual/non-Windows fallback. |
| ASSOCIATIONS | MENU `AssociateWithWindowsAsync` and `OpenWithInternalAssociationAsync`; `src\RikerCommander.ViewModels.Windows\ShellIcons\WindowsShellOpenWithService.cs`: native `SHOpenWithDialog`; `src\RikerCommander.ViewModels\Implementations\Dialogs\InternalAssociationConfiguration.cs`: backward-compatible rule parsing and safe argv expansion; `src\RikerCommander.ViewModels\Services\Implementations\FileSystemNodeFacade.cs`: application-local `OpenWithAsync` fallback. |
| TREE | `src\RikerCommander\Views\MainWindow.xaml`: shared separate-tree host; MENU's identical `DirectoryTree`, `TreeView`, `SeparateTree` dispatch. |
| PREVIEW | `src\RikerCommander.ViewModels\Implementations\MainWindow\QuickViewViewModel.cs`; PANEL's `SetViewMode`/`PanelRowHeight`; GRID's row layout. |
| COLUMNS | MENU's `ConfigureCustomColumnsAsync`, `ParseColumns`, `ShowCustomViewModesAsync`; PANEL's `ShowCustomColumn1`-`ShowCustomColumn4` and custom view-mode state. |
| SORT | `src\RikerCommander.ViewModels\Implementations\MainWindow\FilePanels\Comparers\ComparerBase.cs`, `FileViewModelsComparer.cs`, `FileSystemNodesComparer.cs`; PANEL's `SortFilesAsync` and `GetInsertIndex`. |
| REMOTE | `src\RikerCommander.ViewModels\Implementations\MainWindow\FtpRemotePanelViewModel.cs`: single selected entry, file-only upload/download, client-side hidden filter; `Services\Implementations\FilesOperationsMediator.cs`: single `RemotePanelViewModel`; MENU's FTP/session handlers. |
| NETWORK | `src\RikerCommander.ViewModels\Implementations\Dialogs\NetworkConnectionsDialogViewModel.cs`: resource inventory/command planning; MENU drive/share wrappers; `src\RikerCommander.Services.Environment\Implementations\EnvironmentPathService.cs`: native UNC resolution, reached through `IPathService.GetNetworkPath`. |
| PORT | `src\RikerCommander.ViewModels\Implementations\Dialogs\PortConnectionDialogViewModel.cs`; MENU's `OpenPortConnectionAsync`; custom peer contract documented in the existing implementation tracker. No TC protocol interoperability is claimed by this implementation. |
| SETTINGS | `src\RikerCommander.ViewModels\Implementations\Dialogs\SettingsDialogViewModel.cs`; `src\RikerCommander\Views\Dialogs\SettingsDialog.xaml`: five settings categories including Editor. |
| SESSION | MENU's `SaveSessionStateAsync`/`RestoreSessionStateAsync`/`RestoreWindowGeometry`; `src\RikerCommander\Views\MainWindow.xaml.cs`: startup attach/restore; `src\RikerCommander.Avalonia\Implementations\WindowPositionService.cs` and `Models\WindowGeometry.cs`: normal bounds, persistence and monitor fitting. |
| CUSTOMIZATION | MENU's registry editors, user-command runner, help/report generation; `src\RikerCommander\Views\MainWindow.xaml.cs`: startup registry consumption; `src\RikerCommander\appsettings.json`: upstream repository URL. |

## Total Commander reference material

- Official feature overview: https://www.ghisler.com/featurel.htm (advanced search, configurable command/button bars, multi-rename, integrations).
- Official advanced tutorials: https://www.ghisler.com/advanced.htm (content comparison and synchronization workflows).
- Hosted community wiki, synchronization options: https://www.ghisler.ch/wiki/index.php?title=Synchronize_directories (by-content/ignore-date and directional comparison distinctions).
- Hosted support discussion, timestamp comparison policy: https://www.ghisler.ch/board/viewtopic.php?t=76763 (Shift+F2/newer-file behavior; do not confuse it with the requested size/name-only mode).
- Hosted support discussion, administrative shares: https://www.ghisler.ch/board/viewtopic.php?t=57145 (server-specific administrative-share access, not local `net share` output).
- Hosted support discussion, Save Position: https://www.ghisler.ch/board/viewtopic.php?t=86109 (window size/monitor/placement persistence).

Official-page direct retrieval was unavailable in this session; search-index excerpts were available. Forum/wiki descriptions are supporting references, not a claim that the current TC binary was tested. Exact version-specific UI and edge behavior remain runtime acceptance work.

## Validation

Initial audit: inspected all menu declarations and their supporting implementations and checked the 138-row inventory against XAML. That initial deliverable changed documentation only.

Implementation batch 1:

- Solution build succeeded after the production and test changes.
- **118 view-model tests passed**: `MenuCompatibilityProgressTests`, `WindowGeometryTests`, `EditorSettingsViewModelTests`, `EditorAndLocalOperationGuardTests`, `QuickOperationGuardTests`, `OperationsViewModelTests` (including `TopOperationsViewModelTests`), `SettingsDialogViewModelTests` and `DirectoryComparisonTests`.
- **41 service tests passed**: `NetworkPathTests`, `PathServiceTests` and `TextEditorServiceTests`.
- **25 headless UI tests passed**: `MenuMarkingFlow`, `WindowPositionFlow`, `DirectoryComparisonFlow`, `FilePanelInteractionFlow`, `ArchiveBrowsingFlow` and `MainWindowBindingFlow`. These exercise actual grid marks, prior-selection restoration, saved-selection loading, default shortcut routing, normal/maximized window restore/capture, startup bindings and ZIP/7z navigation.
- Targeted selectors were used, not a full-suite certification. Four previously documented asynchronous directory-loading tests are outside this batch's selectors; no unrelated baseline fixes or skips were introduced.
- Rechecked all IDs, route order, status counts and per-menu totals against the current XAML inventory.
- Remaining manual acceptance: live mapped shares; real multi-monitor/DPI/maximize transitions; external editor launch with installed applications; remote servers and complete TC side-by-side behavior.

Implementation batch 2:

- Solution build succeeded after the production and test changes.
- **196 view-model tests passed** using the batch 1 view-model selectors plus `FileTransferDialogTests`, `FileTransferWorkflowTests`, `FileSystemNodeFacadeTests` and `FilesOperationsMediatorTests`. Existing immediate-transfer tests now assert confirmation and exact destination maps. New coverage checks cancellation, pane/selection changes during a prompt, overlay rechecks, focused fallback, validation, Browse, conflicts and explicit unsuccessful-transfer reporting.
- **50 operation-service tests passed**: selectors `OperationsServiceTests`, `CopyOperationTests`, `CompositeOperationTests`, `OperationsFactoryTests` and `PersistentTransferQueueServiceTests`. Includes explicit renamed-file destinations, recursive renamed-folder mapping, empty directories, queue operation type/results and existing transfer/move safety coverage.
- **38 headless UI tests passed**: the batch 1 UI selectors plus `FileTransferFlow` (13 new cases). Actual F5/F6 command bindings, menu, button and row-context routes open the real dialog; edited TextBoxes update the model; visible action buttons fit the client area. Real temporary files verify cancel, renamed copy/move, in-place rename, recursive/empty-folder transfers, explicit overwrite and skipped-move source preservation.
- Targeted regressions only, not a full-suite certification. The four previously documented asynchronous directory-loading baseline failures were not included, modified or skipped. No real remote server, external clipboard exchange, large-volume transfer or side-by-side TC acceptance was exercised.
- All 138 inventory rows and their ratings are retained; F40/F42 remain Partial with their narrower remaining gaps recorded.

Implementation batch 3:

- Final solution build succeeded. **528 targeted tests passed** across the following component runs; this is not a full-suite certification.
- **67 operation/queue tests passed**: the batch 2 operation selectors plus `TransferSafetyTests`. Fresh transfers and restored never-started entries do not infer completion from equal size/time; chosen conflict policies still apply. The persisted `HasStarted` flag retains existing interrupted-work behavior; older queue files default conservatively to conflict handling.
- **65 headless UI tests passed in one final combined run**: the batch 2 UI selectors plus `CursorAndHelpFlow`, `ClipboardInteropFlow`, `FindFilesDialogViewFlow` and `FindFilesEndToEndFlow`. Includes 24 transfer cases, actual native-format headless payloads, keyboard marks/cursor/refresh, Help, real search DI/Alt+F7/toolbar, captured-source projection and local/archive read-only viewing with state restoration and temp cleanup. Directory comparison now explicitly verifies mark-preserving refresh in both panes.
- **273 view-model tests passed** in one combined run: the batch 2 selectors plus `FileNameFilterTests`, `SearchViewModelTests`, `QuickViewViewModelTests`, `FindFilesDialogTests`, `TransferRenameMaskTests` and `ClipboardOperationsViewModelTests`. Blocked-command tests await both execution failures and their scheduled error notifications; they do not suppress ReactiveUI's global handler.
- **50 Windows + 50 AllPlatforms clipboard-related service tests passed**. Tests use actual temporary sources and verify move/copy effects, missing-source rejection, self/descendant/link protection, captured destinations, unsuccessful moves and unchanged-payload clearing.
- **23 advanced-search service tests passed**, including ZIP and 7z, streamed content boundaries, Unicode encodings, criteria, skips and cancellation. The link test cannot exercise real links without sufficient OS privileges.
- Advanced-search defaults: 10,000 hits; 512 MiB local-file content; 64 MiB per archive entry; 2 GiB and 100,000 entries per archive. Archive viewing uses one read-only temporary entry capped at 32 MiB and cleans it up. Nested archives and unavailable timestamps/attributes are reported, not silently treated as matching criteria.
- Revalidated **138 unique inventory IDs**, all 138 routes in exact XAML declaration order, and per-menu/status totals (**52 / 79 / 7**). The Help replacement preserves the menu-leaf count.
- Scope remains targeted, not a clean full-suite claim. The four documented asynchronous directory-loading baseline failures remain outside the selected regressions. A broader exploratory operations run also reported extraction-fixture and mock-verification failures outside the chosen operation selectors; their baseline was not established and they were not changed here.
- Manual acceptance remains: native Explorer cut/copy round trips, separate-process startup search, real small-screen/DPI layouts, large-volume transfers and side-by-side TC behavior. No remote-transfer enhancement or archive mutation is claimed.
