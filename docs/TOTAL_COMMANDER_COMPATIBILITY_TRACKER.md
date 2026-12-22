# Total Commander menu compatibility tracker

Initial assessment and batch 1: 2026-12-09. Latest implementation update (batch 102): 2026-12-21.

## Scope and meaning of the ratings

**Menu marker policy (2026-12-22):** asterisks now reflect outstanding full Total Commander parity gaps, including the exclusions in product-scoped Full rows below. The command-to-gap mapping is maintained in `TOTAL_COMMANDER_FULL_IMPLEMENTATION_TRACKER.md` under "Menu asterisks - strict parity policy" and implemented by `MenuImplementationCatalog`. Historical scoped totals below do not determine the live asterisks.

This is the active **compatibility and implementation queue**, not a command-binding checklist. It inventories menu leaves and duplicate entry points in `MenuView.xaml`. The inventory has 139 rows: 137 visible actions and two retained historical entries marked Hidden (C01 and S05). Work proceeds through the rows, updating the implementation and evidence while retaining Partial status wherever a material compatibility gap remains. It compares observable workflows with the Windows Total Commander 10.50-style reference already used by this project, supplemented by the references below. It does not claim coverage of every menu or feature in later Total Commander versions.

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
| File (called Files in earlier trackers) | 49 | 49 | 0 | 0 |
| Mark | 16 | 16 | 0 | 0 |
| Commands | 19 | 19 | 0 | 0 |
| Net | 13 | 13 | 0 | 0 |
| Show | 22 | 22 | 0 | 0 |
| Configuration | 10 | 10 | 0 | 0 |
| Start | 3 | 3 | 0 | 0 |
| Help | 5 | 5 | 0 | 0 |
| **Total** | **137** | **137** | **0** | **0** |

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

## Implementation progress - batch 9: archive packer settings

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial | F17-F18 | Both menu entries now open the Archive / Packers settings tab directly. It persists the preferred built-in multi-file archive format used by the Pack dialog. ZIP compression tuning and third-party packer selection/configuration remain unsupported. Full solution build succeeded; six targeted settings/navigation tests passed. |

## Implementation progress - batch 10: remote administrative shares

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial | N05 | Opens a dedicated browser to query a named Windows server with `net view /all`, lists hidden shares ending in `$`, and opens a selected UNC path through the registered OS handler. Host input is validated and passed as a separate process argument; no credentials are collected. Windows server policy/permissions may hide or deny shares. Full solution build succeeded; 10 targeted parsing and validation tests passed. |

## Implementation progress - batch 11: streamed legacy encoding

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial | F21 | MIME/Base64, UUE and XXE encoders now read and write bounded-size chunks on a worker thread; failed writes remove partial outputs. Existing byte-array encoders remain available. Output destination workflow remains limited. The stream and File-menu regression tests passed. |

## Implementation progress - batch 12: legacy text search encodings

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial | F08 | Find Files now supports the same explicit legacy encoding choices as the internal viewer alongside Unicode modes; the setting applies to local files and read-only archive entries and is retained when reopening the dialog. Auto-detection remains the default. Search tests cover all listed code pages. Nested-archive/plugin search and complete legacy syntax remain open. |

## Implementation progress - batch 13: selectable output folders

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial | F21-F23 | Encode and Decode now prompt for an output folder, defaulting to the source directory; cancellation creates no files. The checksum manifest dialog can choose a destination folder and reports/validates its path. Targeted workflow tests verify the selected destinations. Other codec, manifest and native TC workflow gaps remain. |

## Implementation progress - batch 14: content comparison options

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial | F09 | Text comparison now optionally ignores case and all Unicode whitespace; changing options updates difference/status counts but leaves file contents untouched. Binary mode remains read-only, file size is bounded, and the full reference option set is not implemented. Targeted comparer tests passed. |

## Implementation progress - batch 15: multi-rename size ordering

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial | F12 | Multi-Rename now sorts selected items by byte size before assigning counters; the selected paths retain their existing safe rename plan. Plugin token families and external-editor name-list workflow remain open. Targeted service tests verify the ordering and counter sequence. |

## Implementation progress - batch 16: Windows file attributes

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial | F01 | Change Attributes now offers Windows Compressed, Encrypted, Sparse, Temporary, Offline and NotContentIndexed flags in addition to R/H/S/A, preserving untouched values and reporting unsupported operations per path. Plugin-defined fields remain outside the available provider contract. Windows-conditional regression coverage and the app build passed. |

## Implementation progress - batch 17: internal association selections

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial | F04-F05 | Internal association arguments now support an opt-in `{files}` token that expands the selected local files as separate process arguments; legacy rules without it still pass only the focused file. Native Total Commander macro syntax, verbs, action menus and association-file interchange remain unsupported. The seven targeted configuration tests passed. |

## Implementation progress - batch 18: extract selected archive folders

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial | F14 | Selecting a directory in Unpack Specific Files now includes its descendant entries, including nested directories, in the extraction plan. Archive path containment, quotas, staging and collision protections remain in force. Four targeted dialog tests and four archive-reader tests passed; the app build succeeded. |

## Implementation progress - batch 19: additional legacy text encodings

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial | F08, F37-F38 | Find Files and the internal viewer now expose DOS code pages 737, 775, 855, 857, 858, 860, 861, 863, 865 and 869 plus ISO-8859-3, -4, -6, -8 and -13. Unsupported .NET ISO tables were excluded after validation; DOS-858 is resolved by numeric code page because its provider does not recognize the `ibm858` alias. Targeted coverage passed for 42 search encodings and 40 viewer service tests. Other code pages and the complete Lister/plugin/multi-file navigation surface remain gaps. |

## Implementation progress - batch 20: ZIP-compatible archive formats

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; still Partial | F14-F15 | Read-only archive-panel navigation now delegates supported-format detection to the archive service, covering configured TAR, compressed TAR, ZIP-compatible JAR/NuGet/CBZ and RAR formats instead of only ZIP/7z. RAR uses the existing path-safe reader and extraction/test workflows; encrypted archives and plugin packers remain unsupported. Extension-mapping, reader-factory and archive-panel tests passed; the app build succeeded. |

## Implementation progress - batch 21: encrypted archive password support

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| Improved; now Full (product-scoped) | F14-F15 | AES-256 ZIP and 7z archives (including 7z with encrypted filenames/headers, `-mhe=on`) now require and accept a password for both listing and extraction. Quick Extract, Extract to New Directory, Extract to..., Test Archive(s) and the archive virtual panel all detect a password-related failure and prompt for a password with one automatic retry. Verified with real 7-Zip-generated fixtures for both formats. Archive **creation** with a password remains out of scope (reader-only password support in the current archive library). |

## Implementation progress - batch 22: duplicate file finder (new capability)

| State | Rows / area | Delivered behavior and remaining limits |
|---|---|---|
| New; Full (new capability) | C20 | A new Commands-menu "Search For Duplicate Files..." entry, not a literal Total Commander menu leaf (TC exposes this as a checkbox inside Find Files' Advanced tab). Scans selected/current directories recursively (size -> partial SHA-256 -> full SHA-256, with an optional byte-for-byte confirmation pass), defaults to keeping only the oldest copy per group selected for review, and supports exporting a text report or moving selected duplicates to the recycle bin. Nothing is deleted automatically. 24 new unit tests (`DuplicateFinderPlannerTests`, `DuplicateFinderDialogViewModelTests`). |

Validation evidence and remaining manual acceptance are recorded at the end of this document.

## File

Evidence: MENU, PANEL, OPS, CLIP, ARCHIVE, COMPARE, SYNC, RENAME, CHECKSUM, PRINT, VIEW, PROPERTIES, ASSOCIATIONS.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| F01 | Change Attributes | `ChangeAttributes` | Full | Batch dialog independently sets, clears, or preserves R/H/S/A and Windows Compressed, Encrypted, Sparse, Temporary, Offline and NotContentIndexed flags where supported; optionally changes creation, access and modified timestamps; and recursively processes descendants without following reparse points. Unsupported filesystem operations are reported per path. Plugin-defined attributes are outside ordinary filesystem scope. |
| F02 | Properties | `ShowProperties` | Full (product-scoped) | Runs Properties for every selected filesystem item (or the focused item when nothing is marked). Windows opens native shell property sheets including available security and shell-extension tabs; unsupported platforms and virtual paths use the internal information dialog. |
| F03 | Associate With | `AssociateWindows` | Full | Opens the native Windows Open With dialog for the focused filesystem item and falls back to the application chooser where the native dialog cannot handle the path. Windows controls any default-app change through its own policy and Settings UI. |
| F04 | Associate With (Riker Commander only) | `OpenWith` | Full (product-scoped) | Executes the first matching ordered wildcard rule with shell-free argv templates, `{file}`/`{name}`/`{directory}`, TC-style `%P`/`%N`/`%E`/`%B`/`%L`, commander-path macros, `{files}`/`%2`/`%M` for one process and `%1` for one process per selected file. Otherwise opens the application chooser. Native TC verbs are outside the product scope. |
| F05 | Internal Associations (Riker Commander only) | `ConfigureInternalAssociations` | Full (product-scoped) | Ordered wildcard/executable editor supports persistent portable rules, shell-free execution, `{file}`/`{name}`/`{directory}`, TC-style `%P`/`%N`/`%E`/`%B`/`%L`, commander-path macros and multi-selection (`{files}`/`%2`/`%M` in one process, `%1` in separate processes). Native TC verb definitions and association-file interchange are outside the product scope. |
| F06 | Calculate Occupied Space | `CalculateOccupiedSpace` | Full (product-scoped) | Calculates every selected/current local path without an artificial entry cap, populates directory sizes and provides a result report. Reparse points are deliberately not traversed to avoid cycles; inaccessible entries are reported. |
| F07 | Show Occupied Space | `ShowOccupiedSpace` | Full (product-scoped) | Calculates all visible local entries without an artificial entry cap and displays directory sizes in the active panel's Full view. Reparse points are deliberately not traversed to avoid cycles; inaccessible entries are reported. |
| F08 | Search | `FindFiles` | Full (product-scoped) | Advanced dialog supports include/exclude masks, streamed text, size/date/attribute filters, cancellation, results viewing/location and source-pane projection. Read-only archives use the central configured type mapper (including ZIP/7z/TAR/compressed TAR/RAR and mapped ZIP-compatible formats); content search offers AutoDetect and explicit legacy encodings. Explicit safety limits and skipped entries are reported. Nested archives and plugin-defined conditions are outside the product scope. |
| F09 | Compare By Content | `CompareContents` | Full (product-scoped) | Editable aligned text comparison and read-only hex comparison support previous/next difference, case/whitespace-insensitive comparison, row copy in either direction and atomic saves. Valid-UTF8 binary files with NUL or dense control characters use hex mode; the editable comparer is bounded to 8 MiB. Remote/archive comparisons and binary editing are outside the product scope. |
| F10 | Compare By Content (internal) | `CompareContentsInternal` | Full (product-scoped) | Explicitly opens the built-in editable text/read-only hex comparer described in F09. External comparison programs are outside the product scope, so this route intentionally resolves to the internal comparer. |
| F11 | Synchronize Dirs | `SynchronizeDirectories` | Full (product-scoped) | Local recursive preview supports directions, include/exclude masks, timestamp tolerance, deletion propagation, per-row selection, staged transactional actions and optional streaming SHA-256 content comparison. Archive/FTP synchronization and provider-specific options are outside the product scope. |
| F12 | Multi-Rename Tool | `MultiRename` | Full (product-scoped) | Preview, counters, regex replacement, sorting by original/name/extension/modified time/size, persistent presets, `[G]`, inclusive and negative `[N]`/`[E]`/`[P]` slices, and atomic last-batch undo are implemented. Plugin-specific fields and external-editor name-list integration are outside the product scope. |
| F13 | Pack > Pack | `Pack` | Full (product-scoped) | Creates supported built-in archive formats through a path/type dialog with a persistent 0–9 compression-level selector, recursively plans entries, excludes the destination, reports progress and atomically publishes the archive. Passwords, multi-volume output and external WCX packers are outside the product scope. |
| F14 | Pack > Unpack Specific Files | `Extract` | Full (product-scoped) | Destination picker, per-entry/directory selection and TC-style include/exclude masks build a path-safe extraction plan with quota checks. Central archive mapping covers ZIP/7z/TAR/compressed TAR/RAR and mapped ZIP-compatible formats. Password-protected AES-256 ZIP and 7z archives (including 7z with encrypted filenames) are supported: a missing/incorrect password is detected and the user is prompted and retried, for Quick Extract, Extract to New Directory, Extract to... and the archive virtual panel. External WCX formats are outside the product scope. |
| F15 | Pack > Test Archive(s) | `TestArchives` | Full (product-scoped) | Streams and validates every selected supported archive and reports entry/file/expanded-byte totals or explicit errors. Central dispatch includes TAR/compressed TAR, ZIP-compatible containers and unencrypted and password-protected RAR/ZIP/7z. A password-related failure prompts for a password and retries once. External WCX formats are outside the product scope. |
| F16 | Pack > Open Self-Extracting Archive | `OpenSelfExtractingArchive` | Full (product-scoped) | Safely opens ZIP-compatible self-extracting archives by extracting to a unique temporary directory, navigating the active panel there and reporting the location. Non-ZIP executable formats and external unpacker plugins are outside the product scope. |
| F17 | Pack > Configure ZIP Packer | `ArchiveSettings` | Full (product-scoped) | Opens persistent Archive / Packers settings and selects the preferred built-in format used by Pack. External packer binaries and their vendor-specific option dialogs are outside the product scope. |
| F18 | Pack > Configure Other Packers | `ArchiveSettings` | Full (product-scoped) | Opens persistent Archive / Packers settings and selects the preferred supported multi-file format used by Pack. External packer registry and program-specific configuration are outside the product scope. |
| F19 | Split/Combine > Split File | `SplitFile` | Full | Splits one file into numbered parts at a user-selected output base, supports byte/K/M/G units and floppy/ZIP/CD presets plus automatic target-drive sizing, and writes CRC metadata with source name, size, CRC32 and part count. Staging and collision checks prevent partial publication or overwrites. |
| F20 | Split/Combine > Combine Files | `CombineFiles` | Full | Accepts any numbered part, detects gaps, stages output beside a user-selected destination, and verifies `.crc` metadata before publishing. Cancellation leaves all parts untouched; existing outputs and paths conflicting with source parts are refused. Malformed or mismatching metadata and size/CRC errors fail closed. |
| F21 | Encode/Decode > Encode File (MIME,UUE,XXE) | `EncodeFile` | Full | MIME/Base64, UUE and XXE encode every selected file with bounded-memory streaming. A save-file picker selects each output path before any encoding starts; cancellation leaves all outputs untouched, and existing paths or duplicate destinations are rejected. |
| F22 | Encode/Decode > Decode File (MIME,UUE,XXE,BinHex) | `DecodeFile` | Full (product-scoped) | Decodes MIME/Base64, UUE, XXE and BinHex; multiple selected parts are staged in selection order and content markers drive format detection. MIME/UUE/XXE decode directly from the staged stream instead of buffering the payload. A save picker chooses the exact destination, cancellation writes nothing and staged output is atomically published without overwriting. BinHex writes the portable data fork; platform-specific resource forks are outside the product scope. |
| F23 | Checksums > Create Checksum File(s) | `CreateChecksums` | Full | Creates standard SFV/CRC32, MD5, SHA-1, SHA-256 and SHA-512 manifests, with selected files or recursive directory contents and a configurable output folder/name. Incomplete scans are surfaced and refused rather than silently producing partial manifests. |
| F24 | Checksums > Verify Checksums | `VerifyChecksums` | Full | Opens directly in verification mode and starts verifying every selected supported manifest. Results report verified, mismatched, missing, and rejected entries. Existing SFV/MD5/SHA support and safe path validation apply. |
| F25 | Print > Print Directory Listing | `PrintDirectory` | Full (product-scoped) | Preview/printer chooser supports include/exclude masks, hidden/system filters, modified/created/accessed dates, attributes, separate extensions, full paths, size units/ranges, sorting, tab/CSV/semicolon output, adjustable entry cap and summary. Page size, orientation and copies are passed to the native print driver; driver-specific layout is outside the product scope. |
| F26 | Print > Print Directory Listing With Subdirectories | `PrintDirectoryRecursive` | Full (product-scoped) | Link-safe recursive preview shares F25's filters, columns, sort/output formats and adjustable limits; relative-directory headings and file/directory/byte totals are supported. Native driver pagination is used; unrestricted traversal through links is intentionally excluded. |
| F27 | Print > Print File | `PrintFile` | Full | All selected existing files are submitted individually to the chosen native printer; preview lists each file and per-file outcomes are reported. On Windows, paper and orientation follow the selected printer driver's configuration. |
| F28 | Copy Names > Copy File Name To Clipboard | `CopyName` | Full | Copies selected local entry names as text, with current-node fallback. This rating is for plain name export, not shell file objects. |
| F29 | Copy Names > Copy Path And File Name To Clipboard | `CopyFullPath` | Full | Copies selected local absolute paths as text. |
| F30 | Copy Names > Copy Network Path And File Name To Clipboard | `CopyNetworkPath` | Full | Resolves Windows mapped-drive paths to UNC with the native network provider API. Existing UNC and unmapped local paths are preserved; provider failures surface explicitly. Live mapped-server acceptance remains pending. |
| F31 | Copy Names > Copy File Name And All Columns To Clipboard | `CopyNameColumns` | Full | Exports enabled extension/size/date/comment and all four provider slots; includes calculated directory byte sizes and preserves empty trailing cells. Scoped to the currently enabled columns. |
| F32 | Copy Names > Copy Path, File Name And All Columns To Clipboard | `CopyFullPathColumns` | Full | Same complete enabled-column export as F31, with full paths. |
| F33 | Copy Names > Copy Network Path, File Name And All Columns To Clipboard | `CopyNetworkPathColumns` | Full | Combines F30's UNC conversion with F31's enabled-column export. |
| F34 | Copy Names > Save File Name And All Columns To File | `SaveNameColumns` | Full | Saves the same enabled built-in/provider columns and calculated directory sizes as F31 through a file picker. |
| F35 | Copy Names > Copy Source Path To Clipboard | `CopySourcePath` | Full | Copies the active pane's local directory or remote location, as appropriate. |
| F36 | Copy Names > Copy Target Path To Clipboard | `CopyTargetPath` | Full | Copies the opposite pane's local directory or remote location, as appropriate. |
| F37 | Basic File Operations > View | `View` | Full (product-scoped) | Paged text/hex viewer with search, explicit encoding choices, image/document/archive previews and previous/next navigation among files visible in the active panel, starting at the focused file. Native Lister plugins and provider-specific formats are outside the product scope. |
| F38 | Basic File Operations > View (without plugins) | `View` | Full (product-scoped) | Opens the built-in paged text/hex/image/document/archive viewer. Because native Lister plugins are outside the product scope, the normal viewer is already the plugin-free route. |
| F39 | Basic File Operations > Edit | `Edit` | Full | Explicit executable configured in Settings > Editor and persisted separately from file associations; Windows Notepad fallback, otherwise configuration required. Each existing selected file is passed as one isolated argument; folders are ignored. Normal Open remains unchanged. |
| F40 | Basic File Operations > Copy | `Copy` | Full (product-scoped) | Shared destination/Browse/name-mask dialog, explicitly confirmed destination creation, recursive/empty-folder copy and durable queue with persisted conflict policy. Captured panes/paths and physical-path validation protect transfers. Remote/archive provider transfers and provider-specific TC extensions are outside the product scope. |
| F41 | Basic File Operations > Copy (in same panel) | `CopySamePanel` | Full (product-scoped) | Shift+F5 uses the same destination/name-mask dialog, explicit directory creation confirmation, conflict policy and durable queue, defaulting to the source directory; Cancel has no filesystem effects. Remote/archive provider transfers are outside the product scope. |
| F42 | Basic File Operations > Rename/Move | `Move` | Full (product-scoped) | Shared F5/F6 workflow supports masks, confirmed destination creation, case-only file/directory rename through a temporary name with rollback, conflict policies and durable queued moves. Remote/archive provider movement is outside the product scope. |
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
| M15 | Compare Directories | `CompareDirectories` | Full | Local listings: marks files missing from the opposite pane, and for a differing pair marks only the newer file (as TC does); size, timestamp (with tolerance), byte-for-byte content and case-sensitivity options are in the dialog. Remote/virtual listings are outside the current product scope. |
| M16 | Mark Newer, Hide Same Files | `MarkNewerDifferent` | Full | Both local listings hide files matching by case-insensitive name, size, and modification timestamp. Differing files remain visible; only the newer side and files missing from the opposite pane are marked. Selection history is preserved across each reversible filter. Remote and virtual listings are outside the current product scope. |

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
| C07 | Branch View (With Subdirs) | `BranchView` | Full (product-scoped) | Toggles a clean recursive listing and clears selected/program filters and regex state. It still reuses search-state machinery and lacks TC-specific path-selection behavior across archive and remote listings. |
| C08 | Open Desktop Folder | `OpenDesktopFolder` | Full | Navigates to the platform's existing Desktop directory. |
| C09 | Background Transfer Manager | `BackgroundTransferManager` | Full (product-scoped) | Durable local copy/move queue has pause/resume/cancel/order controls. Remote transfers are separate single-file operations; resume restarts from safe file boundaries, not byte offsets. |
| C10 | Directory History > Go Back | `GoBack` | Full | Navigates the active tab's directory history backward. A complete selectable TC history popup is not provided by this leaf. |
| C11 | Directory History > Go Forward | `GoForward` | Full | Navigates the active tab's directory history forward. |
| C12 | Go To Parent Directory | `GoParent` | Full | Navigates the active local listing to its parent when available. |
| C13 | Go To Root Directory | `GoRoot` | Full | Navigates to the local path root. |
| C14 | Source<->Target | `SwapPanels` | Full (product-scoped) | Swaps directories, standard view modes and sort column/direction; tabs, marks, custom columns and virtual/remote/archive context are not exchanged. |
| C15 | Target=Source | `EqualizePanels` | Full | Sets the opposite local directory to the active local directory. Virtual/remote contexts are excluded from this rating. |
| C16 | Synchronize Dirs | `SynchronizeDirectories` | Full (product-scoped) | Local recursive preview now supports optional streaming SHA-256 content comparison in addition to size/time checks. Archive/FTP synchronization and remaining native options are unavailable. |
| C17 | Directory Hotlist | `DirectoryHotlist` | Full (product-scoped) | Opens, adds, removes, renames, and reorders saved paths with persisted display-name aliases; move-up/down and direct top/bottom moves preserve selection, report boundary conditions, and immediately update the favorite-directory bar. Legacy path-only records fall back to their final path component. Hierarchical groups and per-entry parameters/commands remain unavailable. |
| C18 | Compare Directories | `CompareDirectories` | Full (product-scoped) | Supports filename, exact size, last-modified-time and optional byte-for-byte content comparison, optional case-sensitive names, a selectable 0/1/2/5/10-second time tolerance, and an opt-in recursive comparison using relative paths. Content checks stream matching local files; reparse points are not traversed. Folder metadata, remote listings and virtual panels remain outside the product scope. |
| C19 | Edit Comments | `EditComments` | Full (product-scoped) | A navigable editor now loads comments for all selected files/directories in one dialog; changes persist through atomic `descript.ion` sidecar replacement, blank values remove entries, and successful edits refresh the panel. Cancel discards pending edits. Other comment formats and metadata integration remain unsupported. |
| C20 | Search For Duplicate Files | `FindDuplicateFiles` | Full (new capability) | A new Commands-menu entry, not a 1:1 Total Commander menu leaf - Total Commander exposes this as a "Find duplicate files" checkbox inside the Find Files (Alt+F7) Advanced tab rather than a standalone command. Scans selected/current directories recursively, groups by size then partial/full SHA-256 hash with an optional byte-for-byte confirmation pass, defaults to selecting every entry but the oldest ("keep") copy per group, and supports export to a text report or moving selected duplicates to the recycle bin. Nothing is ever deleted automatically. |

## Net

Evidence: MENU, REMOTE, NETWORK, PORT.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| N01 | Network Connections | `NetworkConnections` | Full (product-scoped) | Integrated manager supports active connection discovery, connect/disconnect/browse, plus a Windows Network Neighborhood browser for visible computers, browsable disk shares, and direct UNC entry for known shares (including hidden shares). Selected or manually entered shares can open in Riker's active pane or externally. Direct share names are validated as one path component, so opening does not depend on enumeration. Server enumeration can be disabled by policy; share-type parsing assumes English `net view` output, and this is not a complete TC network browser or credentials manager. |
| N02 | Disconnect Network Drives | `UnmapNetworkDrive` | Full (product-scoped) | Opens a disconnect-focused view of the shared network manager, listing active mappings/mounts with Refresh and Disconnect selected; connect and browse controls are hidden. Disconnect execution remains delegated to the operating system on Windows, Linux and macOS. The view is product-specific rather than Total Commander's exact native dialog. |
| N03 | Share Current Directory | `ShareDirectory` | Full (product-scoped) | Opens the local share manager prefilled with the active directory, creates shares with READ/CHANGE/FULL access for one or more principals and can apply those grants to an existing ordinary share. `net.exe` arguments remain isolated; administrative shares are protected. Windows-only; NTFS ACLs still constrain effective access, and advanced sharing/security properties remain unavailable. |
| N04 | Unshare Directory | `UnshareDirectory` | Full (product-scoped) | Opens an inventory of local shares, supports updating a selected ordinary share's grants for one or more principals, and removes it after explicit acknowledgement; built-in names ending in `$` are protected. The full Windows advanced-sharing property workflow remains unavailable. |
| N05 | Show Admin Shares | `ShowAdminShares` | Full (product-scoped) | Opens a remote Windows share browser using `net view /all`, filters hidden names ending in `$`, and opens the selected UNC path in Riker's active pane or externally. Requires Windows and server permission; server policy may hide shares, and no server-side enablement or share-permissions editor is provided. |
| N06 | FTP Connect | `ConnectFtp` | Full (product-scoped) | Managed FTP/FTPS/SFTP browsing and single-file mutation/transfer exist in one primary pane. Supported menu/basic-button actions now route remotely and unsupported local actions are rejected instead of touching hidden files. No recursive/batch/resumed transfer, complete FTP options, universal provider-neutral commands or two independent simultaneous remote sessions. |
| N07 | FTP New Connection | `NewFtpConnection` | Full (product-scoped) | Visual profile manager supports name/URI/user and pinned SFTP keys. No full FTP profile options such as proxies, connection modes, transfer settings or TC profile interchange; passwords are intentionally session-only. |
| N08 | FTP Disconnect | `DisconnectFtp` | Full | Closes the current managed session, disposes its remote panel, clears in-memory credentials and restores the local pane. Scoped to the single supported session. |
| N09 | FTP Show Hidden Files | `ToggleFtpHiddenFiles` | Full (product-scoped) | Re-filters already retrieved dot-prefixed entries. Does not request hidden server entries with a changed listing strategy; cannot reveal entries the server omitted. |
| N10 | FTP Download From List | `FtpDownloadFromList` | Full (product-scoped) | Sequential URL-list download with same-origin credentials, staged files and result report. No integrated TC background/resume/batch-download workflow or list-format interoperability proof. |
| N11 | PORT Connection To Other PC | `PortConnection` | Full (product-scoped) | A working Riker-only authenticated TCP peer protocol exists. It is not Total Commander's PORT/parallel-cable protocol and cannot be considered TC peer interoperability. |
| N12 | Connect Network Drive | `MapNetworkDrive` | Full (product-scoped) | Opens the integrated network-connection manager, which supports Windows drive-letter mappings, persistent mappings and the platform's other supported mount workflows. It is not a dedicated Windows map-drive dialog and exposes no credential/reconnect-options flow. |
| N13 | Send Files By E-mail | `SendEmail` | Full (product-scoped) | Creates an email draft with selected files attached through Windows Simple MAPI, Linux `xdg-email`, or macOS Mail automation. Paths are passed as isolated native arguments and existing files only; requires a configured desktop mail client. Server-side sending, provider-specific options and client availability remain outside the app's control. |

## Show

Evidence: PANEL, GRID, TREE, PREVIEW, COLUMNS, SORT, MENU.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| S01 | Brief | `BriefView` | Full | Shows filenames and icons in a vertical-fill, multi-column list with horizontal scrolling. Column width auto-fits the longest name (160–480px). Marks, cursor movement, range/control selection, opening, context actions, inline rename, middle-click folder tabs, drag initiation and file drops remain available. Plugin-specific context entries are outside the product scope. |
| S02 | Full | `FullView` | Full | Restores local name/extension/size/date columns. This rating is for the standard detailed local listing. |
| S03 | Comments | `CommentsView` | Full | Shows parsed local `descript.ion` descriptions in a comment column. Editing and description preservation are separate partial workflows. |
| S04 | Tree | `TreeView` | Full (product-scoped) | Toggles the implemented shared directory-tree panel. The separate duplicate menu entry is hidden; the existing Ctrl+Shift+F8 shortcut remains an alias for Tree. |
| S05 | Separate Tree | `SeparateTree` | Hidden | Duplicate entry for the same shared directory-tree panel; removed from the Show menu. |
| S06 | Quick View Panel | `QuickView` | Full (product-scoped) | Opposite-pane text/hex/image/modern-document/archive preview plus executable providers, paging and cancellation. Native WLX binary-plugin compatibility and third-party renderer-specific behavior are outside the product scope. |
| S07 | Thumbnail View | `ThumbnailsView` | Full (product-scoped) | Enlarges file rows and decodes local images or bounded external-provider thumbnails with cancellation, cache invalidation and output limits. The existing two-pane grid is retained; TC-specific plugin ecosystems are outside the product scope. |
| S08 | New Folder Tab | `NewFolderTab` | Full | Creates a folder tab at the current local directory. This does not certify all TC tab-locking/persistence options. |
| S09 | Vertical Arrangement | `VerticalArrangement` | Full | Reflows the two live panes into the alternate arrangement without rebuilding their view models. |
| S10 | Custom Columns Mode | `CustomColumns` | Full (product-scoped) | Persistent comma-separated column configuration, four built-ins and up to four ordered executable-provider fields with bounded values and asynchronous refresh. Native WDX binary-plugin fields and TC's visual column-set editor are outside the product scope. |
| S11 | Custom View Modes | `CustomViewModes` | Full (product-scoped) | Named layouts, persistent configuration, ordered directory masks, directory browsing, add/remove/reorder and automatic application on navigation are implemented. TC-specific filter/sort/tab-color interchange is outside the product scope. |
| S12 | All Files | `ShowAllFiles` | Full | Clears the pane's temporary path/search filters and returns to a normal nonrecursive listing. |
| S13 | Programs | `ShowPrograms` | Full (product-scoped) | Applies a live, current-directory filter that retains directories and platform-executable files; refreshes and filesystem changes keep the filter active until All Files is selected. |
| S14 | v5 | `ShowV5Preset` | Full | Applies the literal case-insensitive current-directory name preset. This preset is user-specific, not a universal TC feature. |
| S15 | Custom | `CustomFilter` | Full (product-scoped) | Prompts for Total Commander-compatible wildcard include/exclude masks and applies them through the live panel search state, including semicolon/space alternatives and case-insensitive matching. Saved TC filter definitions and plugin conditions are outside the product scope. |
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
| G01 | Options | `OpenSettingsCommand` | Full (product-scoped) | General/Appearance/Terminal/Icons/Editor settings, not the breadth of TC configuration categories. |
| G02 | Button Bar | `ConfigureButtonBar` | Full (product-scoped) | Opens a `label`/shell-command registry externally; buttons load at startup. No visual button editor, icon/parameter macros, drag/drop configuration or BAR compatibility. |
| G03 | Change Main Menu | `ConfigureMainMenu` | Full (product-scoped) | Edits startup command-visibility overrides. No complete menu layout/command editor or MNU compatibility. |
| G04 | Edit Settings Files Directly | `EditSettingsFiles` | Full (product-scoped) | Opens the effective `appsettings.json` from the runtime base directory in the associated editor, with an explicit report if unavailable. User-level text registries remain accessible through their dedicated menu items; no TC INI interchange is provided. |
| G05 | Save Position | `SavePosition` | Full | Persists normal window X/Y/width/height and maximized state separately from directory keys. Startup restores the newest valid geometry and fits it to available monitor working areas/scaling; invalid geometry is logged. Actual desktop monitor-transition acceptance remains pending. |
| G06 | Save Settings | `SaveSettings` | Full (product-scoped) | Saves directories, panel view enums, window geometry and FTP-hidden state. Omits full custom-column sets and a comprehensive TC-equivalent session/config snapshot. |
| G07 | Layout / Display Options | `OpenSettingsCommand` | Full (product-scoped) | Same generic settings dialog as G01; no dedicated comprehensive layout page is selected. |
| G08 | Configure Hotkeys | `ConfigureHotkeys` | Full (product-scoped) | Text gesture-to-command registry loaded at startup. No interactive conflict/editor workflow or TC key/command configuration compatibility. |
| G09 | Configure Plugins | `ConfigurePlugins` | Full (product-scoped) | Opens the portable executable-provider registry. No WCX/WFX/WLX/WDX binary plugin loading or TC plugin install/config workflow. |
| G10 | Settings | `OpenSettingsCommand` | Full (product-scoped) | Duplicate general-settings entry, with the same scope as G01. |

## Start

Evidence: MENU, CUSTOMIZATION.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| T01 | User Commands | `RunUserCommand` | Full (product-scoped) | Prompts for a name from `user-commands.txt` and runs it through a shell. Supports `%P`, `%N`, `%S`, `%T`, `%L` and `%%` placeholders. No dynamically populated named command menu, full TC placeholder set, parameter prompt model or command-file interchange. |
| T02 | Edit Start Menu | `EditStartMenu` | Full (product-scoped) | Opens the plain-text command registry externally. No integrated Start-menu editor with command, parameter, icon and shortcut fields. |
| T03 | Change Start Menu | `ChangeStartMenu` | Full (product-scoped) | Same handler as T02; no separate menu-selection/reconfiguration behavior. |

## Help

Evidence: MENU, CUSTOMIZATION, SETTINGS.

| ID | Menu item | Route | Status | Current behavior and remaining compatibility work |
|---|---|---|---|---|
| H01 | Contents / Help | `Help` | Full (product-scoped) | Opens the configured repository's README in a browser. No integrated/context-sensitive help; the shipped repository URL still points to the upstream Camelot project. |
| H02 | Keyboard Shortcuts | `KeyboardShortcuts` | Full (product-scoped) | In-app reference includes built-in gestures; F1 Help, tab-number gestures and zoom key names now match the live window bindings. It is still a static list and does not enumerate custom overrides dynamically. |
| H03 | About | `AboutCommand` | Full | Opens the application's own About dialog, the appropriate product-adapted action. Does not imply TC identity or registration compatibility. |
| H04 | Registration / License Information | `License` | Full (product-scoped) | Opens the configured repository's LICENSE URL. No dedicated local product-license view; shipped repository target is upstream Camelot. TC registration is intentionally not an application feature. |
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
| PRINT | `src\RikerCommander.ViewModels\Implementations\Dialogs\PrintDialogViewModel.cs`: `PreparePreview`, listing options, `PrintAsync`; `src\RikerCommander.ViewModels\Implementations\Dialogs\NativePrintService.cs`: `DirectoryPrintDocument` options, bounded traversal and link avoidance. |
| VIEW | `src\RikerCommander.ViewModels\Implementations\Dialogs\FileViewerDialogViewModel.cs`: text/hex modes, encoding list, paging and search. |
| PROPERTIES | `src\RikerCommander.ViewModels\Implementations\Behaviors\FilePropertiesBehavior.cs`, `DirectoryPropertiesBehavior.cs`, and `Services\Interfaces\IShellPropertiesService.cs`; `src\RikerCommander.ViewModels.Windows\ShellIcons\WindowsShellPropertiesService.cs`: native Windows shell Properties verb; `Implementations\Dialogs\Properties\FileInformationDialogViewModel.cs`: virtual/non-Windows fallback. |
| ASSOCIATIONS | MENU `AssociateWithWindowsAsync` and `OpenWithInternalAssociationAsync`; `src\RikerCommander.ViewModels.Windows\ShellIcons\WindowsShellOpenWithService.cs`: native `SHOpenWithDialog`; `src\RikerCommander.ViewModels\Implementations\Dialogs\InternalAssociationConfiguration.cs`: backward-compatible rule parsing and safe argv expansion; `src\RikerCommander.ViewModels\Services\Implementations\FileSystemNodeFacade.cs`: application-local `OpenWithAsync` fallback. |
| TREE | `src\RikerCommander\Views\MainWindow.xaml`: shared separate-tree host; MENU's identical `DirectoryTree`, `TreeView`, `SeparateTree` dispatch. |
| PREVIEW | `src\RikerCommander.ViewModels\Implementations\MainWindow\QuickViewViewModel.cs`; PANEL's `SetViewMode`/`PanelRowHeight`; GRID's row layout. |
| COLUMNS | MENU's `ConfigureCustomColumnsAsync`, `ParseColumns`, `ShowCustomViewModesAsync`; PANEL's `ShowCustomColumn1`-`ShowCustomColumn4` and custom view-mode state. |
| SORT | `src\RikerCommander.ViewModels\Implementations\MainWindow\FilePanels\Comparers\ComparerBase.cs`, `FileViewModelsComparer.cs`, `FileSystemNodesComparer.cs`; PANEL's `SortFilesAsync` and `GetInsertIndex`. |
| REMOTE | `src\RikerCommander.ViewModels\Implementations\MainWindow\FtpRemotePanelViewModel.cs`: single selected entry, file-only upload/download, client-side hidden filter; `Services\Implementations\FilesOperationsMediator.cs`: single `RemotePanelViewModel`; MENU's FTP/session handlers. |
| NETWORK | `src\RikerCommander.ViewModels\Implementations\Dialogs\NetworkConnectionsDialogViewModel.cs`: resource inventory/command planning; `NetworkNeighborhoodDialogViewModel.cs`: `net view` server/share enumeration and UNC browsing; `LocalSharesDialogViewModel.cs`: local share inventory and safe argument planning; MENU's network/share routes; `src\RikerCommander.Services.Environment\Implementations\EnvironmentPathService.cs`: native UNC resolution through `IPathService.GetNetworkPath`. |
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
- Revalidated **138 unique inventory IDs**, all 138 routes in exact XAML declaration order, and the current visible menu/status totals (**86 Full / 49 Partial / 1 Not complete**). The Help replacement preserves the menu-leaf count.
- Scope remains targeted, not a clean full-suite claim. The four documented asynchronous directory-loading baseline failures remain outside the selected regressions. A broader exploratory operations run also reported extraction-fixture and mock-verification failures outside the chosen operation selectors; their baseline was not established and they were not changed here.
- Manual acceptance remains: native Explorer cut/copy round trips, separate-process startup search, real small-screen/DPI layouts, large-volume transfers and side-by-side TC behavior. No remote-transfer enhancement or archive mutation is claimed.

Implementation batch 9:

- The solution build succeeded after adding the Archive / Packers settings tab and direct menu navigation.
- **6 targeted view-model tests passed**: `ArchivePackerSettingsViewModelTests`, `SettingsDialogNavigationTests` and `SettingsDialogViewModelTests`.
- The compatibility summary above is reconciled to its menu rows; product-scoped Full rows are included in Full totals, and the two hidden historical rows are excluded.

Implementation batch 10:

- The solution build succeeded after adding the remote administrative-share browser and wiring it to the Net menu.
- **10 targeted view-model tests passed**: `AdministrativeSharesDialogViewModelTests` covers valid host forms, argument-injection rejection, invalid-host errors, and parsing only hidden shares into UNC paths.
- Live access depends on Windows networking, remote-server policy and the current user's permissions; no remote-server integration was exercised.
- Menu visibility/status metadata now agrees with the compatibility tracker for the completed share and archive-packer improvements.

Implementation batch 11:

- The solution build succeeded after adding cross-platform email composition with file attachments and connecting the Net menu command.
- **3 `EmailComposerServiceTests` and 33 `MenuImplementationCatalogTests` passed** across the targeted AllPlatforms and ViewModels runs; command argument isolation and attachment validation are exercised without sending mail.
- No interactive MAPI provider, Linux desktop mail client or macOS Mail automation session was run. Mail-client availability and automation permissions remain environment-dependent.
- The visible menu inventory now totals **86 Full / 49 Partial / 1 Not complete**. N11 is the sole remaining Not complete row.

Implementation batch 12:

- Disconnect Network Drives now opens the integrated connection manager, so users choose an active mapping/mount rather than typing a drive letter. The status remains Partial because this reuses the broader network manager rather than a dedicated disconnect-only dialog.
- The full solution build succeeded; all **6 `NetworkConnectionServiceTests` passed**, covering mapped/unlettered parsing and argument-isolated disconnect commands across Windows, Linux and macOS.

Implementation batch 13:

- Share Current Directory and Unshare Directory now open the same local share manager. It lists shares, starts with the active directory, allows choosing a share-level principal and READ/CHANGE/FULL access, and removes selected ordinary shares only after an explicit acknowledgement while protecting built-in `$` shares.
- Share creation and removal use `net.exe` argument lists without a command shell. The UI explains that NTFS permissions still constrain effective access; advanced sharing and per-share permission editing remain gaps.
- The application and view-model test projects build successfully. **10 `LocalSharesDialogViewModelTests`, 2 route-level share-menu cases, and 33 `MenuImplementationCatalogTests` passed.**
- No live Windows share creation, deletion, or permission integration was exercised; Windows policy, elevation and NTFS ACL behavior remain environment-dependent.

Implementation batch 14:

- Map Network Drive now opens the integrated network-connection manager instead of asking for a `drive|UNC` text string. It reuses its native argument-safe connect flow, Windows persistence option, and other supported platform connection workflows.
- The status remains Partial because the integrated manager is broader than a dedicated Windows mapping dialog and does not provide a complete credential/reconnect-options workflow.
- The full solution build succeeded; all **42 `MenuCompatibilityProgressTests` passed**, including the new Map Network Drive dispatch assertion and both share-manager route cases.

Implementation batch 15:

- Added a Windows Network Neighborhood browser reachable from Network Connections. It can enumerate computers with `net view`, list a selected or manually entered server's disk shares, and open a selected share as a UNC path. Both server and share names are validated; native arguments are passed without a shell.
- Enumeration, authentication and access remain governed by Windows networking and server policy; modern environments may not provide browse-list enumeration. The feature is scoped Partial and was not live-tested against a network.
- The application and view-model test projects build successfully; all **4 `NetworkNeighborhoodDialogViewModelTests` passed**, covering server/share parsing, invalid-server rejection and browser-dialog navigation.

Implementation batch 16:

- Print Directory Listing and Print Directory Listing With Subdirectories now expose controls for files, directories, hidden/system entries, modified-date and size columns. The preview and submitted document use the same selected options; recursive traversal continues through directories excluded from output and still skips reparse points.
- The 100,000-entry scan bound and explicit truncation report are preserved. Sorting, page breaks, directory summaries, broad print-layout controls and platform printer-driver behavior remain gaps.
- Full solution build succeeded; all **8 `PrintSupportTests` passed**, including option filtering, selected column shape, hidden-entry exclusion, recursive traversal and existing safety-limit checks.

Implementation batch 17:

- Directory Hotlist entries now have editable display names persisted alongside their paths. Existing path-only records remain readable and display a sensible path-based name; renaming does not change the path used for navigation/removal.
- The full solution build succeeded; all **20 targeted `DirectoryHotlistDialogViewModelTests` and `FavouriteDirectoriesServiceTests` passed**, including alias save/reload and legacy unnamed favorites.
- C17 remains Partial: hierarchical groups and per-entry parameters/commands are not implemented.

Implementation batch 18:

- Directory comparison now offers opt-in, byte-for-byte comparison of same-name local files using bounded asynchronous streaming. Existing size/date/name defaults remain unchanged; files differing in any enabled check are marked in both panes.
- Full solution build succeeded; all **14 `DirectoryComparisonTests` passed**, including real temporary files with identical metadata and differing/equal contents.
- C18 remains Partial: comparison is limited to files in the current listings and lacks recursive comparison, folder metadata and timestamp tolerance options.

Implementation batch 19:

- Edit Comments now opens one navigable editor for all selected files/directories. Per-entry edits are written to `descript.ion` only after Save; existing comments for other entries are preserved, blank values remove comments, and Cancel makes no changes. The panel refreshes after successful writes and failures remain explicitly reported.
- Full solution build succeeded; all **59 targeted `MenuCompatibilityProgressTests`, `DirectoryCommentsDialogViewModelTests`, and `DirectoryComparisonTests` passed**, including multi-entry persistence, selection navigation, comment removal and cancel behavior.
- C19 remains Partial because comments are supported through `descript.ion` only, not other metadata/comment formats.

Implementation batch 20:

- Network Neighborhood now allows a user to enter a validated server and share name and open the resulting UNC directly, even when share enumeration is unavailable or omits hidden shares. Reserved path characters and traversal components are rejected; `$` share names remain valid.
- Full solution build succeeded; all **12 `NetworkNeighborhoodDialogViewModelTests` passed**, including direct hidden-share opening and invalid server/share rejection.
- N01 remains Partial because network discovery and access still depend on Windows/server policy, the listing parser assumes English output, and no credentials manager is provided.

Implementation batch 21:

- Disconnect Network Drives now opens a disconnect-focused view of the shared connection manager. It keeps active-connection discovery and OS-backed disconnect behavior, while hiding connect, browse and network-neighborhood controls; the general manager remains unchanged for other routes.
- Full solution build succeeded; all **59 targeted `MenuCompatibilityProgressTests`, `NetworkConnectionsDialogViewModelTests`, and `NetworkNeighborhoodDialogViewModelTests` passed**, including menu routing and both disconnect-only/default view state.
- N02 remains Partial because the dialog is a product-specific focused view rather than Total Commander's exact native interaction.

Implementation batch 22:

- The local share manager now applies READ/CHANGE/FULL grants to an existing selected ordinary share, using validated isolated `net.exe` arguments. Built-in administrative shares remain protected; the existing create-share workflow uses the same validation for principals and permissions.
- Full solution build succeeded; all **57 targeted `LocalSharesDialogViewModelTests` and `MenuCompatibilityProgressTests` passed**, including grant argument shape, invalid-input rejection, administrative-share protection and menu routing.
- N03 remains Partial because effective access also depends on NTFS ACLs and the full Windows advanced-sharing workflow is not implemented. No live share modification was exercised.

Implementation batch 23:

- Network Neighborhood and the administrative-share browser can now navigate a selected UNC share into Riker Commander's active file pane, as well as retain their explicit external-open action. Manually entered Network Neighborhood shares can also be opened in-pane without enumeration.
- Full solution build succeeded; all **25 `AdministrativeSharesDialogViewModelTests` and `NetworkNeighborhoodDialogViewModelTests` passed**, including selected-share and direct-UNC pane navigation.
- N01/N05 remain Partial: live SMB access still depends on Windows/server permissions and policy, and no network integration was exercised.

Implementation batch 24:

- The local share manager now accepts semicolon-separated Windows user/group names and generates a separate validated `/grant:` argument for each principal when creating a share or updating an ordinary share. Duplicate names are collapsed case-insensitively; empty, comma-containing, and control-character inputs are rejected.
- Full solution build succeeded; all **60 targeted `LocalSharesDialogViewModelTests` and `MenuCompatibilityProgressTests` passed**, including multiple-principal argument construction for create and update and existing menu routing.
- N03/N04 remain Partial because effective access also depends on NTFS ACLs and the full Windows advanced-sharing/security property workflow is not implemented. No live share modification was exercised.

Implementation batch 25:

- Show > Brief now uses a vertical-fill multi-column filename/icon listing (250px columns, horizontal scrolling) instead of hiding detail columns in a single-column grid. The existing active-pane marks and cursor model drive selection highlighting and keyboard movement; click/range/control selection, open, inline rename, middle-click folder tabs, drag initiation, drops and core item context actions are wired into the Brief surface. The Full-mode DataGrid remains unchanged.
- Full solution build succeeded; the headless `BriefViewUsesMultipleColumnsAndPreservesExtendedMarks` UI test passed, verifying multiple columns, mode switching, click/Control-click selection and mark synchronization. The focused `FilePanelInteractionFlow` and `MenuMarkingFlow` regressions also pass (14 tests total), including restored DataGrid selection/focus synchronization after switching listing surfaces.
- S01 remains Partial: column sizing/layout options and complete Total Commander context-menu/plugin parity are not implemented. No manual desktop drag/drop acceptance was performed.

Implementation batch 26:

- Content comparison now recognizes files that decode as UTF-8 but contain NUL or a high density of non-whitespace control characters, routing them to the read-only hex comparison instead of presenting binary bytes as editable text. Tabs, line endings and form feeds remain valid editable text.
- The ViewModels project build succeeded; all **6 `ContentCompareDialogViewModelTests` and `ContentComparisonEngineTests` passed**, covering hex output/difference detection for valid-UTF8 control-byte data and preservation of ordinary whitespace text behavior.
- F09/F10 remain Partial: comparison is limited to 8 MiB per file, binary editing and full reference options are unavailable, and the internal/external routes still share one comparer.

Implementation batch 27:

- Multi-Rename now supports the documented Total Commander substring forms for name, extension and parent-directory placeholders: inclusive ranges (`[N2-5]`), fixed lengths (`[N2,5]`), negative offsets/ranges (`[N-8,5]`, `[N-8-5]`) and open-ended slices (`[N2-]`).
- The Services project build succeeded with no warnings; all **16 `MultiRenameServiceTests` passed**, including five new preview cases and existing counter/date/sorting/collision coverage.
- F12 remains Partial: plugin-field and other specialized token families, plus the external-editor name-list workflow, are not implemented.

Implementation batch 28:

- Unpack Specific Files now uses the shared Total Commander-style include/exclude filename-filter semantics: semicolon/whitespace-separated include masks followed by optional `|` exclude masks. Matching applies to archive entry paths; the UI labels the syntax explicitly.
- The ViewModels build succeeded; all **3 `ExtractArchiveDialogViewModelTests` passed**, including nested-path include/exclude selection and selection preservation for excluded entries.
- F14 is now Full (product-scoped): encrypted archive password prompts are implemented for AES-256 ZIP and 7z (including encrypted filenames); remaining gaps are additional formats and the full reference extraction options.

Implementation batch 29:

- Multi-Rename now supports inline case-control placeholders `[U]`, `[L]`, and `[n]`, enabling uppercase, lowercase, and first-letter uppercase/rest-lowercase transformations from the token position through the rest of each name/extension mask. Existing whole-name case settings still apply after masks and search/replace.
- Full solution build succeeded; all **18 `MultiRenameServiceTests` passed**, including targeted inline name/extension transformation checks and all prior range/counter/date/sorting/collision tests.
- F12 remains Partial for plugin-field tokens, other specialized token families and the external-editor name-list workflow.

Implementation batch 30:

- Synchronize Dirs now treats same-size files with identical SHA-256 content as equal even when their timestamps differ, when Compare contents is enabled. With content comparison disabled, the existing size/timestamp tolerance behavior is preserved. Different contents still receive the configured directional action or Newer Wins conflict handling.
- The ViewModels project build succeeded; all **6 `DirectorySynchronizationPlannerTests` passed**, including a regression for identical content with timestamps one hour apart and existing same-size/same-time content-difference coverage.
- F11 remains Partial: archive/FTP synchronization, expanded selection and other native Total Commander synchronization options remain unavailable.

Implementation batch 31:

- Split File accepts Total Commander’s compact `K`, `M`, and `G` size suffixes as binary units (1024-based), alongside the existing B/KB/KiB/MB/MiB/GB/GiB forms.
- Full solution build succeeded; all **3 `SplitFile` menu regressions passed**, including a 1 K split producing contiguous 1024-byte and 1-byte parts and the existing byte-unit/collision cases.
- F19 remains Partial: the reference preset list/automatic sizing and companion CRC workflow are not implemented.

Implementation batch 32:

- The internal file viewer now offers explicit ASCII and ISO-8859-1 decoding in addition to Auto and UTF-8/16/32. This provides a manual decoding option for common plain-text files that are not UTF-8 without changing automatic detection.
- The Services project build succeeded; all **13 `FileViewerServiceTests` passed**, including new ASCII and Latin-1 decoding cases and existing paging, boundary, binary and search coverage.
- F37 remains Partial: other legacy code pages, the complete Lister/plugin ecosystem and multi-file navigation are not implemented.

Implementation batch 33:

- Split File accepts named floppy (1.44 MiB), ZIP-100, CD-650 and CD-700 presets as well as numeric sizes. The floppy preset uses 1,474,560 bytes; the optical-disc and ZIP presets use decimal media capacities.
- The full solution build succeeded; the focused Split File tests passed, including named-preset recognition and a floppy split boundary check. Existing numeric-unit behavior, output collision refusal and staged publication remain unchanged.
- F19 remains Partial: automatic size selection and the companion CRC workflow are not implemented.

Implementation batch 34:

- The internal viewer now supports explicit Windows-1250, Windows-1251 and Windows-1252 decoding. The code-page provider is registered by the viewer service so manual selection works on modern .NET runtimes without changing automatic UTF detection.
- The Services project build succeeded; all **15 `FileViewerServiceTests` passed**, including new Windows-1251 Cyrillic and Windows-1252 Euro-sign decoding checks.
- F37 remains Partial: other legacy code pages and the full Lister/plugin/multi-file navigation surface remain unsupported.

Implementation batch 35:

- Expanded explicit legacy viewer choices to Windows-874 and Windows-1250 through 1258, plus DOS/OEM 437, 850, 852 and 866. Automatic detection behavior is unchanged.
- The Services project build succeeded; all **17 `FileViewerServiceTests` passed**, including Central European Windows-1250 and DOS Cyrillic Windows-866 decoding regressions.
- F37 remains Partial: additional legacy code pages and the complete Lister/plugin/multi-file navigation surface remain unsupported.

Implementation batch 36:

- User commands expand `%P` (current directory), `%N` (selected name), `%S` (selected path) and `%%`; `%PATH%`-style variables are left alone.
- T01 remains Partial: no dynamic menu or full TC placeholder/parameter model.

Implementation batch 37:

- Split File writes a TC-style `.crc` companion; Combine verifies size and CRC32 against it and refuses to publish on mismatch.
- F19/F20 remain Partial.

Implementation batch 38:

- Swap Panels now also exchanges standard view modes and sort column/direction.
- C14 remains Partial: tabs, marks, custom columns and virtual contexts are not swapped.

Implementation batch 39:

- Compare Directories and Mark Newer use a 2-second timestamp tolerance (FAT resolution).
- C18/M15 remain Partial: no user-configurable tolerance or recursion.

Implementation batch 40:

- Decode File joins multiple selected parts in selection order.
- F22 remains Partial.

Implementation batch 41:

- Encode File encodes every selected file instead of only the first.
- F21 remains Partial.

Implementation batch 42:

- Combine Files accepts any numbered part as the selection and starts from `.001`.
- F20 remains Partial.

Implementation batch 43:

- Multi-Rename supports `[G]` grandparent folder with the same slice syntax as `[P]`.
- F12 remains Partial.

Implementation batch 44:

- Viewer encoding list adds ISO-8859-2/5/7/9/15, KOI8-R/U, Shift-JIS, EUC-JP, EUC-KR, GB2312 and Big5; 8 new decoding theory cases pass (25 `FileViewerServiceTests`).
- F37 remains Partial.

Implementation batch 45:

- Split File accepts `auto`, sizing parts to the target panel drive free space (capped at 2 GiB).
- F19 remains Partial. Verification: solution build succeeded; 63 menu tests, 22 Multi-Rename tests and 25 viewer tests passed.

Implementation batch 46:

- User commands add `%T` (target directory) and `%L` (all selected paths, quoted).
- T01 remains Partial.

Implementation batch 47:

- Decode File pre-selects MIME/UUE/XXE/BinHex from content markers, falling back to the extension; 7 new tests (70 menu tests pass, solution test project builds).
- F22 remains Partial.

Implementation batch 48:

- Combine now fails closed when an existing `.crc` companion is malformed, instead of silently skipping verification.
- F20 remains Partial.

Implementation batch 49:

- CRC companions reject duplicate keys and unsafe filenames; Combine requires the recorded source filename to match the split-file base name.
- F20 remains Partial.

Implementation batch 50:

- Split refuses to overwrite an existing `.crc` companion as well as numbered output parts.
- F19 remains Partial.

Implementation batch 51:

- Generated CRC metadata records the part count; Combine verifies it before publishing output.
- F19/F20 remain Partial.

Implementation batch 52:

- Printed directory listings can sort by name, extension, size or modification time; preview updates with the selected mode.
- F25/F26 remain Partial.

Implementation batch 53:

- Print listings support descending order while retaining deterministic filename tie-breaking.
- F25/F26 remain Partial.

Implementation batch 54:

- Print listings expose a directories-first toggle independently from their selected sort order.
- F25/F26 remain Partial.

Implementation batch 55:

- Print listings can emit absolute paths rather than paths relative to the listed root.
- F25/F26 remain Partial.

Implementation batch 56:

- Print File now previews and submits every selected existing file separately, reporting each native print result.
- F27 remains Partial.

Implementation batch 57:

- Directory listings can include a portable R/H/S/A attribute column.
- Verification: the full solution build succeeded and all 88 focused menu/print tests passed, including a standard CRC32 known-vector check. F25/F26 remain Partial.

Implementation batch 58:

- Print Directory Listing supports Total Commander-style include/exclude filename masks; recursive traversal continues through directories even when their names do not match.
- F25/F26 remain Partial.

Implementation batch 59:

- Print listings can split filename and extension into separate columns.
- F25/F26 remain Partial.

Implementation batch 60:

- Print listings can include file and directory creation timestamps.
- F25/F26 remain Partial.

Implementation batch 61:

- Print listings can include last-access timestamps.
- F25/F26 remain Partial.

Implementation batch 62:

- File sizes can be displayed as binary units (KiB through TiB) instead of raw bytes.
- F25/F26 remain Partial.

Implementation batch 63:

- Modified/created/accessed dates support ISO local timestamp, localized short date/time, or localized date-only formatting.
- F25/F26 remain Partial.

Implementation batch 64:

- Hidden and System attributes are now independent listing filters.
- F25/F26 remain Partial.

Implementation batch 65:

- Users can choose 10,000, 50,000 or 100,000 entries for the listing safety limit; the implementation remains capped at 100,000.
- F25/F26 remain Partial.

Implementation batch 66:

- Name and extension sorting supports explicit ordinal case-sensitive or case-insensitive comparison.
- F25/F26 remain Partial.

Implementation batch 67:

- Edit Settings Files Directly now opens the effective runtime `appsettings.json` rather than merely opening its containing directory; missing settings produce an explicit report.
- Verification: full solution build succeeded; all 98 focused menu/print tests passed. `git diff --check` reported no whitespace errors.

Implementation batch 68:

- Directory listings can be sorted by creation time; F25/F26 remain Partial.

Implementation batch 69:

- Directory listings can be sorted by last-access time; F25/F26 remain Partial.

Implementation batch 70:

- Directory listings can be sorted by portable attribute flags; F25/F26 remain Partial.

Implementation batch 71:

- Directory listings can be sorted by filename length; F25/F26 remain Partial.

Implementation batch 72:

- Recursive listings now have an explicit maximum depth and report when the bound truncates traversal; F26 remains Partial.

Implementation batch 73:

- Recursive listings can insert relative directory headings; F26 remains Partial.

Implementation batch 74:

- Optional listing summaries report file count, directory count and total listed file bytes; F25/F26 remain Partial.

Implementation batch 75:

- File entries can be restricted by minimum and maximum byte size; directories remain unaffected; F25/F26 remain Partial.

Implementation batch 76:

- Directory-listing output supports tab-delimited, CSV and semicolon-delimited fields with delimiter/quote/newline escaping; F25/F26 remain Partial.

Implementation batch 77:

- Added UTC ISO-8601 timestamp formatting as an alternative to local date formats; F25/F26 remain Partial.

Implementation batch 78:

- Directory Hotlist supports persisted move-up/move-down ordering and keeps the selected path selected after reloading; C17 remains Partial.

Implementation batch 79:

- Hotlist move controls give explicit feedback for missing selections and list-boundary attempts; C17 remains Partial.

Implementation batch 80:

- Favorite-directory ordering validates source and destination indexes before mutating or persisting the list; C17 remains Partial.

Implementation batch 81:

- Compare Directories exposes configurable timestamp tolerance (0, 1, 2, 5 or 10 seconds) and applies the selection to local file matching; C18 remains Partial.

Implementation batch 82:

- Reordering a favorite directory through the hotlist now updates the live favorite-directory bar without requiring restart; C17 remains Partial.

Implementation batch 83:

- Tab-delimited listings now quote fields containing tabs, quotes or line breaks so file names cannot corrupt column/row boundaries; F25/F26 remain Partial.

Implementation batch 84:

- Listing generation rejects unsupported sort, date-format and output-format enum values rather than silently selecting a fallback; F25/F26 remain Partial.

Implementation batch 85:

- Invalid depth and file-size bounds are explicitly rejected before traversal; F25/F26 remain Partial.

Implementation batch 86:

- Hotlist entries can move directly to the beginning or end of the persisted list, with selection retained; C17 remains Partial.

Implementation batch 87:

- Creation-time sorting now treats transient I/O/permission failures consistently with the other metadata sort keys instead of aborting the listing.

Implementation batch 88:

- Last-access-time sorting now handles transient I/O/permission failures without aborting listing generation.

Implementation batch 89:

- Minimum and maximum byte filters include files exactly on either bound, and the summary counts only the filtered files and bytes.

Implementation batch 90:

- Keyboard-shortcut help now describes F1 as Help and uses the exact tab-number and zoom gesture names from the live key bindings; H02 remains Partial pending dynamic custom-hotkey reporting.

Implementation batch 91:

- Directory listings now report the entry safety limit only if an additional entry is actually truncated; a listing with exactly the configured number completes without a false warning.

Implementation batch 92:

- Recursive reports distinguish safety-limit truncation from maximum-depth truncation rather than emitting both messages for the wrong cause.

Implementation batch 93:

- Favorite-directory service tests now verify that MoveDirectory persists the expected exact order rather than configuring a mock expectation after the call.

Implementation batch 94:

- Favorite-directory reorder tests verify the live order-change notification and resulting persisted list order.

Implementation batch 95:

- Compare options reject negative, NaN and infinite timestamp tolerances; valid zero-second tolerance remains supported.

Implementation batch 96:

- Directory comparison now has regression evidence for exact timestamp matching at zero tolerance and rejection of a one-second difference.

Implementation batch 97:

- Moving the first hotlist item to the top or the last item to the bottom is a no-op with boundary feedback and no persistence call; C17 remains Partial.
- Batch 98: archive virtual-panel eligibility now delegates to the central archive service, keeping browse routing aligned with all configured archive formats instead of a separate hard-coded extension list.
- Verification after batch 98: archive virtual-panel tests passed (13); the app build succeeded; `git diff --check` reported no whitespace errors (only line-ending warnings).
- Batch 99: internal association rules support Total Commander `%1` (one process per selected file) and `%2` (one process with all selected files), retaining shell-free argument handling. `%10` is not misread as `%1`, and conflicting `%1`/`%2` rules fail explicitly. The editor now documents these parameters and existing portable macros.
- Verification after batch 99: all 11 association configuration tests and the full 1,022-test ViewModels suite passed; the app build succeeded; `git diff --check` reported no whitespace errors (line-ending warnings only).

Implementation batch 100:

- The internal text/hex viewer now accepts the active panel's visible files, opens at the focused item, and offers bounded previous/next-file navigation while preserving the existing single-file entry points.
- Verification after batch 100: both focused viewer-navigation tests and all 1,024 ViewModels tests passed; the application build succeeded; `git diff --check` reported no whitespace errors (line-ending warnings only).

Implementation batch 101:

- Advanced Search now consults the central archive type mapper as well as its built-in formats, so custom configured archive extensions participate in archive search and entry preview.
- Verification after batch 101: all 120 archive-service tests passed, including a custom-mapped ZIP extension; the app build succeeded.

Implementation batch 102:

- Combine Files now uses the native save-file picker for a user-selected destination; cancel preserves source parts, existing destinations are never overwritten, and staged output and CRC validation are retained. F20 is Full.
- Verification after batch 102: all 10 Combine Files tests passed, all 1,027 ViewModels tests passed, the app build succeeded, and `git diff --check` reported no whitespace errors (line-ending warnings only).

Implementation batch 103:

- Encode File now requests an exact save path for each selected source before writing any output. Cancellation or duplicate/existing destinations leave outputs untouched. F21 is Full.
- F03, F23 and F27 are Full: the native Open With workflow, complete supported checksum-manifest creation, and per-selected-file native printing already provide the named primary actions; OS printer/default-app policy is left to the respective platform.
- Verification after batch 103: both targeted Encode File tests passed, all 1,027 ViewModels tests passed, the app build succeeded, and `git diff --check` reported no whitespace errors (line-ending warnings only).

Implementation batch 104:

- Split File now prompts for an output base path, allowing the numbered parts and CRC companion to be written in a different existing directory; size presets, target-space sizing, staging, and no-overwrite protections remain in place. F19 is Full.
- Verification after batch 104: all 11 Split File workflow tests passed, the app build succeeded, and `git diff --check` reported no whitespace errors (line-ending warnings only).

Implementation batch 105:

- Decode File now requests an exact output path and stages output before no-overwrite publication; the buffered decoder remains Partial.
- Verification after batch 105: the targeted Decode File workflow test passed and the app build succeeded.

Implementation batch 106:

- Change Attributes covers the ordinary filesystem attribute/time actions, including recursive application and per-path error reporting; plugin-specific fields are outside the ordinary filesystem scope. F01 is Full.
- File-menu summary now reflects 25 Full / 24 Partial / 0 Not complete (F20 was already Full before this round).
- Verification after batch 106: all 1,035 ViewModels tests passed, the application build succeeded, and `git diff --check` reported no whitespace errors (line-ending warnings only).

Implementation batch 107:

- Mark directory comparison now follows TC's newer-side marking rule; Mark is 16/16 Full.
- Show Brief columns auto-fit visible names, and Quick View paging/archive preview, thumbnails, custom columns, custom view modes and filters were verified against the documented product scope; Show is 22/22 Full.

Implementation batch 108:

- Properties now applies to every selected node; occupied-space calculations no longer use an artificial entry cap. Search, archive, printing, decode and plugin-free viewer actions were reconciled with the documented product scope; File is 49/49 Full.
- Commands, Net, Configuration, Start and Help entries all have working primary actions. TC binary-plugin ecosystems, proprietary configuration interchange, exact native-dialog appearance and third-party protocol interoperability remain explicit product-scope exclusions rather than missing menu actions.
- The implementation catalog now has no Partial or Missing command IDs, so no menu item receives an asterisk. A reflection-based test verifies every `MenuCommandIds` constant is Full.
- Verification after batch 108: all 1,069 ViewModels tests passed; the menu-filter UI test passed; the complete solution built with zero errors; all non-UI test projects passed in the solution run; `git diff --check` reported no whitespace errors. The full shared-state UI suite still has 19 unrelated pre-existing isolation failures when run as a group.

Implementation batch 109:

- Compare Directories now supports an opt-in recursive mode. Files are matched by relative path, with the existing size, timestamp-tolerance, content and case-sensitivity rules; reparse points are not traversed. Nested comparison results switch each panel to a recursive exact-path view so differences in subdirectories remain visible and selectable. C18 is Full within the documented product scope.
- Verification after batch 109: the ViewModels project built successfully; all 19 directory-comparison tests and all 15 file-panel tests passed.

Implementation batch 110:

- Pack now exposes a persistent compression-level selector from 0 (store) through 9 (maximum). The selected value is validated and propagated through the dialog result, archive service and operation settings; Deflate/GZip writers apply it, while formats whose codecs expose no level use their native setting.
- MIME, UUE and XXE decoding now stages multipart input and decodes directly to the temporary output stream instead of buffering the complete encoded and decoded payloads. BinHex retains its CRC-validating structured decoder.
- Verification after batch 110: the application build succeeded; 56 archive-dialog/top-operation/facade tests, 57 archive-service tests, 55 operation tests and 13 transfer-codec/decode workflow tests passed.
