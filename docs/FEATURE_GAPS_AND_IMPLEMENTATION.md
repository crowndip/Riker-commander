# Riker Commander stability, feature-gap, and implementation tracker

This document is the source-of-truth backlog for turning Riker Commander into a safe,
cross-platform, Total Commander-style file manager. Update it in the same pull
request as the implementation. A feature is **Complete** only when production
code, automated tests, UI integration (when applicable), documentation, and
Windows/Linux verification are present.

## Status legend

| Status | Meaning |
|---|---|
| Implemented | Production code and regression tests were added, but full platform verification is still pending. |
| Complete | Implemented, tests pass, UI/documentation are integrated, and supported platforms were verified. |
| Partial | A usable layer exists, but UI, edge cases, tests, or platform work is missing. |
| Planned | Accepted gap with an intended design, but no implementation yet. |
| Blocked | Requires an architectural decision or prerequisite. |
| Rejected | Deliberately out of scope; rationale must be recorded. |

Priority uses **P0** (data loss/security), **P1** (public-beta blocker), **P2**
(important parity), and **P3** (enhancement).

---

## 1. Stability and security remediation

| ID | Priority | Status | Gap / risk | Implementation and evidence | Remaining work |
|---|---:|---|---|---|---|
| STAB-001 | P0 | Implemented | Copying directly into an existing destination could leave stale trailing bytes, truncate the old file before success, and leave partial output on cancellation. | `FileService.CopyAsync` now copies to a unique sibling temporary file, flushes through the operating-system cache, verifies the staged bytes against an incremental SHA-256 hash, copies metadata, and moves it into place only after success. `EnvironmentFileService.OpenWrite` uses `FileMode.Create`. Tests cover shorter overwrites, pre-cancelled copies preserving the destination, monotonic verification progress, and corruption blocking commit. | Execute on Windows and Linux, including disk-full, locked-file, read-only destination, storage-corruption injection, and power-loss simulations. |
| STAB-002 | P0 | Implemented | Move could delete sources after one of multiple copy operations failed or was skipped. | `CompositeOperation` now requires every operation in the prerequisite group to be `Finished` before a destructive follow-up group can start. A regression test uses one failed and one successful copy and verifies that no source delete runs. | Add directory-tree, conflict-skip, cancellation, and permission-failure integration cases. |
| STAB-003 | P0 | Implemented | Composite success checked the final callback operation repeatedly instead of checking every operation in the group. | Corrected the predicate to inspect each operation's state and added fault tracking for an internal operation that throws before publishing a terminal state. | Stress test simultaneous completion and cancellation races. |
| STAB-004 | P1 | Implemented | Progress event cleanup accidentally subscribed again, retaining operations and duplicating progress events. | `CompositeOperation.UnsubscribeFromEvents` now removes both state and progress handlers. | Add a weak-reference/duplicate-callback regression test. |
| STAB-005 | P1 | Implemented | Unexpected exceptions were logged but left the public operation permanently `InProgress`. | `AsyncOperationStateMachine` now transitions unexpected non-cancellation failures to `Failed`; the existing exception test now asserts the terminal state. | Surface a user-facing error payload instead of state alone. |
| STAB-006 | P1 | Implemented | A second Riker Commander instance that failed to acquire the mutex still called `ReleaseMutex`, causing an exception. | `Program` tracks mutex ownership and releases only when acquired. | Add process-level single-instance tests on Windows and Linux. |
| STAB-007 | P1 | Implemented | Recursive-search cancellation was only passed to `Task.Run` and was ignored once enumeration started. | The token is now checked for every enumerated node. A regression test cancels after the first node and verifies the second is untouched. | Add cancellation support inside slow platform enumeration APIs where possible. |
| SEC-001 | P0 | Partial | SharpCompress 0.32.2 is in known unsafe/outdated ranges for archive extraction and TAR parsing. | Central package version upgraded to 0.50.9, the patched version named by the November 2026 TAR resource-exhaustion advisory. A ZIP `../` escape regression test was added. | Run the archive suite against 0.50.9; add absolute-path, mixed-separator, symlink/hardlink, archive-bomb, encrypted, and malformed-archive tests. Retain explicit destination-containment checks even when the dependency also protects them. |
| SEC-002 | P1 | Implemented | Archive extraction lacked cancellation, resource quotas, an explicit containment policy, safe commit/rollback, and progress. | `IArchiveReader.ExtractAsync` now accepts cancellation and progress; the reader validates every normalized destination, rejects absolute/traversal/link entries and existing reparse points, enforces entry-count/per-entry/total-byte limits against both metadata and actual bytes, refuses overwrite, stages each file, and rolls back files/directories created by a failed extraction. Single-file compression readers also support cancellation, quotas, staging, cleanup, and progress. Regression tests cover traversal, overwrite preservation, entry/byte limits, rollback, temporary-file cleanup, pre-cancellation, and monotonic completion progress. | Execute the expanded suite on Windows and Linux; add hard-link, sparse-file, encrypted, malformed, race, and format-specific hostile fixtures. |
| STAB-008 | P1 | Implemented | Pause/unpause were exposed by public interfaces but threw `NotImplementedException`. | The invalid legacy contract was removed first. Iteration 29 reintroduces tested pause/resume specifically for durable copy/move queue jobs: queued work pauses immediately and active work cancels the current staged file before resuming from unfinished mappings. | Extend cooperative byte-stream pause to future managed remote providers; local transfer pause is intentionally file-boundary safe. |
| STAB-009 | P1 | Planned | Reparse-point/symbolic-link behavior is inconsistent and recursive operations can traverse unexpected trees. | None. | Define `Skip`, `CopyLink`, and `FollowWithCycleDetection` policies; make the selected policy explicit in copy, move, delete, size, search, and archive operations. |
| STAB-010 | P1 | Partial | File operations lacked byte-level progress, copied-file verification, and a durable operation journal. | Transactional local copies stream through a pooled buffer, hash the bytes while copying, flush and read back for SHA-256 verification, and report monotonic progress. Iteration 29 adds atomically persisted copy/move descriptors, serial execution, safe pause/resume, queue ordering and paused restart recovery that rebuilds unfinished mappings. | Add compression-stream and remote-provider byte progress, configurable verification policy, staged-file discovery/cleanup after process death, and byte-offset continuation for remote protocols that support it. |
| STAB-011 | P0 | Implemented | Cancelling archive pack/extract left the internal operation `InProgress`, so the composite operation could wait forever. | Pack and extract operations now translate cancellation and unexpected failures into terminal internal states before rethrowing. Regression tests cover cancellation before start and verify that the processor is not invoked. | Stress test cancellation during large archive streams and during final commit on Windows and Linux. |
| STAB-012 | P0 | Implemented | Archive creation wrote directly to the destination, so failure or cancellation could destroy an existing archive and leave partial output. It also accepted sources outside the selected root and could include its own output. | Archive creation now preflights and deduplicates sources, rejects out-of-root and link/reparse-point sources, excludes its destination, writes to a unique sibling staging file, and atomically replaces the destination only after successful finalization. Tests verify cancellation preserves an existing archive and removes staging files. | Add disk-full, locked destination, final-rename race, Unicode/case-collision, and process-termination integration tests on Windows and Linux. |

---

## 2. Startup, configuration, dependencies, and delivery

| ID | Priority | Status | Gap | Implementation and evidence | Remaining work |
|---|---:|---|---|---|---|
| START-001 | P1 | Implemented | Packaged builds loaded `appsettings.json` from the current working directory and could derive a null database directory from `EntryAssembly.Location`. | Configuration now uses `AppContext.BaseDirectory`; the database is stored under the user's application-data/configuration directory with safe fallbacks. | Add packaged-startup tests for MSI, portable Windows, Linux tar/DEB/RPM, and macOS app bundle. Add migration from the legacy database location. |
| CI-001 | P1 | Implemented | Workflows installed SDK 8 while the solution targets .NET 10; publish commands were framework-ambiguous; actions used `setup-dotnet@v1`. | Workflows use `setup-dotnet@v4` and SDK 10. Iteration 20 aligns active build, publish, package paths, scripts, README and install documentation to `net10.0`. | Execute every workflow and pin actions by commit SHA for supply-chain hardening. |
| CI-002 | P1 | Planned | No enforced warnings-as-errors, analyzers, API compatibility, or mutation testing. | None. | Add nullable annotations, .NET analyzers, formatting checks, dependency review, code coverage gates, and dangerous-operation mutation tests. |
| DEP-001 | P2 | Planned | Avalonia 0.10.x and several dependencies are old. | SharpCompress was handled separately under SEC-001. | Plan an incremental Avalonia upgrade with visual regression tests; review LiteDB, ReactiveUI, and packaging libraries for advisories and compatibility. |

---

## 3. SuperCommander-inspired features

No SuperCommander implementation code is copied verbatim. The feature behavior is
used as a reference and reimplemented against Riker Commander's service boundaries.

| ID | Priority | Status | Feature | Current implementation | Definition of complete |
|---|---:|---|---|---|---|
| FEAT-001 | P1 | Partial | Total Commander-style multi-rename | Added `IMultiRenameService`, rule/item/preview/result models, DI registration, a two-phase `MultiRenameService`, and an Avalonia dialog available through Ctrl/Meta+M and the file-list context menu. The dialog binds the active panel selection, provides a live preview, patterns, counters, replacement/regex options, case conversion, collision errors, per-row inclusion plus Include all/none controls, and safe apply. Iteration 25 adds deterministic name/extension/date ordering, persistent named presets with atomic JSON writes, and a collision-safe in-memory undo journal for the latest successful batch. Inclusion changes and undo destinations are revalidated immediately before mutation. Unit tests cover expansion, ordering, presets, collisions, swaps, staging rollback, undo, stale-preview destination creation, exclusion, and excluded-source collisions. | Fully localize validation/status text, persist undo history across restarts if desired, and add Windows/Linux end-to-end UI tests. |
| FEAT-002 | P2 | Implemented | Directory comparison and synchronization | Iteration 26 adds a dedicated preview grid with per-row selection, left-to-right, right-to-left and newer-wins modes, include/exclude masks, timestamp tolerance, conflict reporting, optional directional deletion propagation, reparse-point-safe traversal, staged replacement and rollback-aware deletion. Regression tests cover directional actions, deletion policy, masks and newer-wins conflicts. | Execute Windows/Linux UI and large-tree tests; add cancellation/progress and restart-persistent resumability as post-parity transfer-manager enhancements. |
| FEAT-003 | P2 | Partial | Internal viewer | Added an F3/context-menu read-only viewer with bounded 64 KiB pages, text and hex modes, BOM-aware and BOMless UTF-16/UTF-32 detection, explicit encoding selection, binary-content warnings, page navigation, cancellation, encoding-boundary-safe sequential paging, and cancellable full-file find-next with overlapping windows so boundary-spanning matches are found. Service tests cover bounded windows, BOM handling, BOMless UTF-16, binary detection, UTF-8 page boundaries, hex formatting, cancellation, size limits, search wrapping, case handling, and cross-window search. | Add large-file page jumping, image mode, legacy code-page support, localized runtime messages, and Windows/Linux end-to-end tests. |
| FEAT-004 | P2 | Planned | Advanced search | Existing search is name/specification oriented and recursive cancellation is now functional. | Add date, size, attributes, regex, content/encoding, archive-content, duplicate, and result-panel workflows with bounded concurrency. |
| FEAT-005 | P2 | Partial | Archive browsing as a virtual directory | Iteration 14 safely opens ZIP-compatible self-extracting archives into a temporary panel directory with traversal protection. | Replace the temporary extraction bridge with a read-only virtual provider; then safe copy-out, add/update, nested archive policy, password UI and provider-neutral operations. |
| FEAT-006 | P2 | Partial | FTP/FTPS/SFTP provider | Iterations 35–40 add session-authenticated FTP/explicit-FTPS/SFTP, a visual credential-free profile manager, a managed remote provider hosted directly in either primary panel position, live hidden-file filtering, metadata, navigation, transactional selected-file downloads, collision-safe file upload, remote create-directory, rename and confirmed delete. SFTP requires a pinned SHA-256 host key; authenticated list downloads use exact-authority credential isolation. | Add certificate policy UI, recursive and resumed background transfers, public-key authentication, background-queue integration, richer overwrite policy, and platform end-to-end tests. |
| FEAT-007 | P2 | Implemented | Checksums | Added Total Commander-compatible CRC32/SFV, MD5 and SHA-1 plus SHA-256/SHA-512 calculation, manifest creation and verification, cancellation, duplicate/malformed/unsafe-path rejection, missing/mismatch reporting, symbolic-link traversal protection, atomic manifest commit, an Avalonia results dialog, context-menu entry, Ctrl/Meta+Shift+C, and byte/file progress in both the service and dialog. Local file copies perform automatic SHA-256 read-back verification before commit. Tests cover known hashes for every algorithm, every manifest format, progress, spaces, deduplication, mismatch, missing files, traversal, duplicate entries, cancellation cleanup, and copy-verification failure. | Optional BLAKE2, localization of runtime messages, and Windows/Linux UI verification are enhancements rather than Total Commander screenshot blockers. |
| FEAT-008 | P2 | Planned | Duplicate finder | Not present. | Size grouping, partial hash, full cryptographic hash, optional byte confirmation, safe result review, and no automatic destructive action. |
| FEAT-009 | P3 | Planned | Branch/flat view | Not present. | Provider-aware recursive projection with source-path column, cancellation, link policy, and scalable virtualization. |
| FEAT-010 | P3 | Planned | Embedded command line | Riker Commander launches a terminal but does not provide a TC-style command line tied to the active panel. | Per-tab current directory, quoting/escaping, command history, environment inheritance, and explicit shell selection. |

---

## 4. Total Commander parity matrix

The matrix tracks product-level parity, not isolated helper classes.

| Capability | Riker Commander status | Notes / next ID |
|---|---|---|
| Cross-platform twin panels | Complete | Existing core strength: Windows, Linux, and macOS. |
| Tabs, favorites, persistence | Complete | Preserve through refactoring and add migration tests. |
| Copy/move/delete and conflicts | Partial | Core exists; P0 fixes landed, but STAB-008 through STAB-010 remain. |
| Recycle Bin / trash | Partial | Platform implementations exist; add cross-filesystem and permission tests. |
| Background operation list | Implemented | Iteration 29 adds a durable serial copy/move queue, queued/running/paused state, progress, pause/resume, cancellation, ordering and paused restart recovery. |
| Multi-rename | Partial | Safe backend, live-preview UI, per-row inclusion, ordering, persistent presets, and last-batch undo are implemented under FEAT-001; localization and platform end-to-end verification remain. |
| Internal viewer | Partial | F3 text/hex paged viewer and full-file cross-window search are implemented under FEAT-003; page jumping, image mode, legacy code pages, and platform verification remain. |
| Opposite-panel Quick View | Implemented | Iteration 32 adds ordered wildcard external providers with no-shell one-argument execution, cancellation, timeout and output limits, plus bounded in-memory text extraction for modern Microsoft Office and OpenDocument packages. Existing image, text, hex, paging and lifecycle behavior remains. PDF, video, legacy Office and organization-specific formats use the portable provider contract rather than Windows-only WLX binaries. |
| Advanced search/content search | Partial | FEAT-004. |
| Directory compare/synchronize | Implemented | FEAT-002; iteration 26 adds a selectable preview grid, filters, timestamp tolerance, conflict handling and optional directional deletion propagation. |
| Duplicate finder | Planned | FEAT-008. |
| Checksums/manifest verification | Implemented | Total Commander-compatible CRC32/SFV, MD5 and SHA-1 plus SHA-256/SHA-512 calculation and safe manifest create/verify UI are implemented under FEAT-007, including progress and copied-file SHA-256 verification. |
| Split/combine files | Planned | Add after transactional operation primitives are reusable. |
| Archive pack/extract | Partial | Safe staged extraction and transactional creation, cancellation, quotas, containment, rollback, progress, archive-entry selection, and full-stream multi-format archive testing are implemented under SEC-001/SEC-002/STAB-011/STAB-012; password UI plus platform and hostile-fixture verification remain. |
| Archive-as-directory | Partial | FEAT-005; ZIP-compatible SFX files can be opened through a safe temporary extraction bridge. |
| FTP/FTPS/SFTP | Partial | FEAT-006; managed dual-panel sessions now support download, single-file upload, create-directory, rename and confirmed delete; recursive/resumed/background transfers and public-key authentication remain. |
| Custom columns and thumbnails | Implemented | Iteration 27 adds visual named view-mode management and ordered directory-mask automation. Iteration 33 adds bounded external thumbnail providers and a metadata-aware cache. Iteration 34 adds up to four ordered, cancellable, cached `content` provider columns beside the built-in fields. |
| Configurable keyboard shortcuts/button bar | Partial | Iteration 16 loads user gestures and working shell-command buttons at startup; visual editing, conflict UI and live reload remain. |
| File-content compare/editor | Implemented | Iteration 26 adds a synchronized aligned two-column diff UI with editing, row transfer, difference navigation, atomic saves and bounded read-only hexadecimal binary comparison. |
| Plugin/provider API | Blocked | Stabilize provider and operation contracts before committing to binary compatibility. |
| Total Commander plugin compatibility | Blocked | Windows-only bridge conflicts with cross-platform design; evaluate WFX/WLX/WDX separately after a native Riker Commander API exists. |
| Localization | Complete | Existing Riker Commander strength; all new UI strings must use resources. |
| Total Commander-style main menu | Partial | Iterations 12–20 command-bind every screenshot action. All 138 leaves are command-bound; iteration 24 adds selective archive extraction/testing, iteration 25 completes rename/tree workflows, iteration 26 adds integrated content comparison, synchronization preview/execution and CD Tree, and iteration 27 adds visual internal-association and automated custom-view-mode management. Remaining product-level differences are explicitly partial in `TOTAL_COMMANDER_SCREENSHOT_GAP_TRACKER.md`. |

---

## 5. Architectural work packages

### A. Operation safety foundation (P0/P1)

1. Keep all writes staged in the destination directory.
2. Commit with an atomic same-filesystem rename where the platform guarantees it.
3. Track success per source item; never infer deletion safety from aggregate counts.
4. Treat skipped items as **not moved**.
5. Preserve the original destination until source read, destination write, flush, and
   verification all succeed.
6. Surface cleanup failures and retain recoverable journals instead of hiding them.
7. Make cancellation, links, metadata, sparse files, permissions, and alternate data
   streams explicit policies.

### B. Provider model (P1/P2)

Introduce provider-neutral `NodeId`, capabilities, read/write streams, enumeration,
metadata, and server-side operations. A transfer coordinator—not either provider—must
own local↔archive↔remote copies, verification, conflict handling, and progress.

### C. UI integration (P1/P2)

Keep dialogs and keyboard commands in ViewModels. Services must not depend on Avalonia.
Every destructive dialog needs a preview/plan model that is independently testable.
Multi-rename is the first implementation following this pattern.

---

## 6. Required verification suites

### File operations

- overwrite shorter/longer/zero-byte files;
- cancel before open, mid-stream, after flush, and before commit;
- disk full, quota exceeded, permissions, read-only destination, locked files;
- concurrent destination creation/change;
- sparse files, large files, metadata failures, links/junctions and cycles;
- one failed item among many during move;
- process termination with staged files present.

### Archives

- `../`, rooted paths, mixed separators and Unicode normalization;
- symlink/hardlink escape attempts;
- duplicate names and case collisions;
- decompression bombs and entry/total-size limits;
- encrypted, corrupt, truncated, nested and very large archives.

### Multi-rename

- swaps and longer cycles;
- case-only changes on case-insensitive filesystems;
- selected versus unselected destination collisions;
- hidden files, multi-dot names, directories with dots, Unicode and normalization;
- invalid/reserved names on each target OS;
- regex timeout and invalid expressions;
- failures during staging, commit, and rollback;
- external changes between preview and apply.

### Packaging

- clean-user first start;
- read-only installation directories;
- paths containing spaces and non-ASCII characters;
- upgrades with an existing database/settings store;
- Windows portable/MSI, Linux tar/DEB/RPM, and macOS bundle.

---

## 7. Change log

### 2026-12-07 hardening and parity pass

- Implemented STAB-001 through STAB-007.
- Upgraded SharpCompress for SEC-001; hostile-archive validation remains open.
- Implemented START-001 and CI-001.
- Added the FEAT-001 multi-rename engine and tests; UI integration remains open.
- Added this tracker and the Total Commander parity matrix.

### 2026-12-07 iteration 5

- Integrated the multi-rename backend into an Avalonia dialog.
- Added Ctrl+M on Windows/Linux and Meta+M on macOS, plus a file-list context-menu entry.
- Added live preview for name/extension patterns, counters, date/time placeholders,
  literal or regular-expression replacement, and case conversion.
- Added pre-apply revalidation so a destination created after preview blocks the operation.
- Added a regression test for stale-preview destination collisions.
- Added `docs/ITERATION_5_RELEASE_NOTES.md` with build, run, usage, and verification notes.

### 2026-12-07 iteration 6

- Replaced bulk archive extraction with explicit contained, quota-limited, cancellable, no-overwrite extraction.
- Added staged archive-file commits and best-effort rollback for content created by a failed extraction.
- Added archive traversal, overwrite, quota, rollback, cleanup, and cancellation regression tests.
- Added SHA-256/SHA-512 calculation and safe checksum manifest create/verify services.
- Added a checksum dialog, selected-file calculation, context-menu integration, and Ctrl/Meta+Shift+C.
- Added checksum tests for known values, round trips, mismatch/missing states, unsafe/duplicate paths, and cancellation cleanup.
- Added `docs/ITERATION_6_RELEASE_NOTES.md` with build, run, usage, and verification notes.

### 2026-12-07 iteration 7

- Added pooled, chunked local-copy progress and wired it into operation progress events.
- Corrected composite progress weighting across multi-stage operations and ignored empty stages.
- Added byte/file progress reporting to checksum calculation, manifest creation, and verification.
- Added a live progress bar and current-file indicator to the checksum dialog.
- Removed the unimplemented pause/unpause contract and impossible pause states instead of reporting a capability that never stopped I/O.
- Made cancellation before operation start terminal and harmless, without invoking an uninitialized composite operation.
- Added regression tests for copy/checksum progress, multi-stage progress weighting, empty groups, and pre-start cancellation.
- Bumped the application version to 0.3.2 and added `docs/ITERATION_7_RELEASE_NOTES.md`.

### 2026-12-07 iteration 8

- Fixed archive cancellation so pack/extract operations always enter a terminal state instead of hanging the composite operation.
- Made archive creation transactional: stage beside the destination, finalize, then atomically replace while preserving an existing archive on failure or cancellation.
- Added archive source-root containment, link/reparse-point rejection, duplicate entry-path detection, and self-output exclusion.
- Added monotonic progress reporting for archive creation and extraction and wired it into the existing operations UI.
- Added regression tests for archive progress, cancellation cleanup, destination preservation, out-of-root rejection, and terminal cancellation states.
- Added `global.json` to make the .NET 10 SDK baseline and roll-forward policy explicit.
- Bumped the application version to 0.3.3 and added `docs/ITERATION_8_RELEASE_NOTES.md`.

### 2026-12-07 iteration 9

- Added SHA-256 read-back verification for every staged local file copy before commit.
- Added an operating-system flush for staged `FileStream` copies and reserved progress for verification.
- Added a regression test proving a verification mismatch cannot replace the destination.
- Added per-row inclusion to the multi-rename preview with Include all/none controls.
- Revalidate included rows immediately and treat excluded source names as occupied destinations.
- Added multi-rename exclusion and excluded-source collision regression tests.
- Corrected `docs/INSTALL.md` to require the .NET 10 SDK and list complete restore/build/test/run commands.
- Bumped the application version to 0.3.4 and added `docs/ITERATION_9_RELEASE_NOTES.md`.

### 2026-12-07 iteration 10

- Added a read-only internal file viewer available through F3 and the file context menu.
- Added bounded 64 KiB paging so opening a large file never loads the complete file into memory.
- Added text and fixed-width hexadecimal modes, BOM-aware UTF encoding detection, explicit encoding selection, and binary-content warnings.
- Added page-local find-next with ordinal case-sensitive or case-insensitive matching and a bounded match list.
- Added cancellation and strict 1 MiB service-side page-size limits.
- Added viewer service regression tests for paging, encoding, binary detection, hex output, cancellation, validation, and search.
- Bumped the application version to 0.3.5 and added `docs/ITERATION_10_RELEASE_NOTES.md`.

### 2026-12-07 iteration 11

- Replaced page-local viewer search with cancellable full-file find-next and wrap-around.
- Added overlapping search windows so matches split across read boundaries are found without loading the whole file.
- Prevented UTF-8, UTF-16, and UTF-32 sequential pages from splitting complete encoded characters.
- Added conservative BOMless UTF-16LE/BE and UTF-32LE/BE detection and stopped valid Unicode text from being misclassified as binary solely because its encoded bytes contain zeroes.
- Preserved bounded memory, query-length limits, read-only streams, and cancellation checks during every search window.
- Added regression tests for UTF-8 page boundaries, BOMless UTF-16, cross-window search, wrap-around, case-insensitive matching, and cancellation.
- Bumped the application version to 0.3.6 and added `docs/ITERATION_11_RELEASE_NOTES.md`.

### 2026-12-08 iteration 12

- Added a stable menu command registry and active-panel command dispatcher.
- Command-bound 61 Total Commander-style menu leaves and explicitly disabled
  60 capabilities whose backends do not yet exist; no enabled leaf remains a
  clickable no-op.
- Added selection all/none/invert/by-extension, save/restore selection,
  root/branch/all-files navigation, reverse sort, panel swap/equalize, and
  name/path/column clipboard exports.
- Added cut intent with safe move-on-paste and fixed both invalid Paste context
  menu bindings.
- Added global Total Commander-style shortcuts and
  `docs/MENU_FEATURE_TRACKER.md`.
- Bumped the application version to 0.3.7 and added
  `docs/ITERATION_12_RELEASE_NOTES.md`.

### 2026-12-08 iteration 13

- Raised command-bound menu coverage from 61 to 91 of 121 leaves and reduced
  explicitly disabled capabilities from 60 to 30.
- Added attributes, content comparison, ZIP tests, split/combine, MIME/Base64,
  directory printing, same-panel copy, wildcard selection and opposite-panel
  directory comparison/newer marking.
- Added directory-tree, system/volume reports, `descript.ion` comments, network
  neighborhood/mail integration, Quick View and program filtering.
- Added the reusable `TextInputDialog`, four keyboard shortcuts and
  `docs/ITERATION_13_RELEASE_NOTES.md`.
- Bumped the application version to 0.3.8.

### 2026-12-08 iteration 14

- Raised command-bound menu coverage from 91 to 104 of 121 leaves and reduced
  explicitly disabled capabilities from 30 to 17.
- Added recursive directory synchronization with preview, directional and
  newer-wins modes, transactional replacement and conservative no-delete policy.
- Added safe opening of ZIP-compatible self-extracting archives in temporary
  panel directories with traversal protection.
- Added credential-free FTP profile handoff plus Windows `net use`/`net share`
  administration with captured output.
- Added a persistent user-command registry and native/unsorted enumeration mode.
- Added `docs/ITERATION_14_RELEASE_NOTES.md` and bumped the application version
  to 0.3.9.

When changing a row, also update this change log and link the implementing commit or
pull request once the project is under version control.

### 2026-12-08 iteration 24

- Added bounded archive-entry enumeration and selective extraction to the archive reader/service/operation stack.
- Added an **Unpack Specific Files** dialog with per-entry selection, wildcard masks, select all/none, and safe background extraction.
- Replaced the ZIP-only test command with full-stream validation across all archive families already supported by Riker Commander.
- Added archive listing, selective extraction, rollback, test-result, and selection-dialog regression coverage.
- Bumped the application version to 0.5.4 and added `docs/ITERATION_24_RELEASE_NOTES.md`.

### 2026-12-08 iteration 25

- Added deterministic multi-rename ordering before counter expansion.
- Added bounded, atomically persisted named multi-rename presets.
- Added a collision-safe in-memory undo journal and two-phase restore for the latest successful rename batch.
- Routed **Show → Tree** to the existing recursive, lazily loaded embedded tree.
- Added ordering, preset persistence, undo success, and occupied-destination regression tests.
- Bumped the application version to 0.5.5 and added `docs/ITERATION_25_RELEASE_NOTES.md`.

### 2026-12-08 iteration 26

- Added a dedicated synchronized content-comparison dialog with bounded line alignment, editable text rows, difference navigation, atomic per-side save, and read-only binary hex mode.
- Added a dedicated directory-synchronization preview and execution dialog with selectable actions, filters, timestamp tolerance, conflicts and optional directional deletion propagation.
- Routed Commands → CD Tree and `Alt+F10` to the recursive lazy embedded tree.
- Added content-alignment and synchronization-planning regression tests.
- Raised screenshot parity to 69 implemented, 14 partial and 0 missing actions; bumped the version to 0.5.6.

### 2026-12-08 iteration 27

- Added an ordered visual internal-association editor with native executable selection, validation, duplicate prevention and atomic persistence.
- Added a visual custom-view-mode manager with named column sets, ordered directory masks, native directory selection, manual apply and automatic switching on either panel after navigation.
- Preserved the previous text configuration formats and added parser, persistence, compatibility, matching and validation tests.
- Raised screenshot parity to 71 implemented, 12 partial and 0 missing actions; bumped the version to 0.5.7.

### 2026-12-08 iteration 28

- Added a dedicated print-preview and native printer-queue dialog for file, directory and recursive-directory printing.
- Added Windows queue discovery and registered-application `Print`/`PrintTo` submission, plus CUPS discovery and `lp` job submission on Linux/macOS.
- Added copies, paper-size and orientation controls, bounded/reparse-safe directory documents and argument-isolated process execution.
- Added six print regression tests and raised screenshot parity to 72 implemented, 11 partial and 0 missing actions; bumped the version to 0.5.8.

### 2026-12-08 iteration 29

- Routed copy and move jobs through an atomically persisted, serial background-transfer queue.
- Added per-job pause/resume, cancellation and up/down ordering in the Commands → Background Transfer Manager panel.
- Added crash recovery that restores interrupted transfers paused and resumes only unfinished work from a safe staged-file boundary.
- Added queue persistence and restart-resume regression tests.
- Raised screenshot parity to 73 implemented, 10 partial and 0 missing actions; bumped the version to 0.5.9.

### 2026-12-08 iteration 15

- Raised command-bound main-menu coverage from 104 to all 121 leaves and removed
  the final 17 disabled entries.
- Added brief/full/comments/large-icon/custom panel modes, `descript.ion` comment
  loading, dynamic detail columns and the advertised keyboard shortcuts.
- Added persisted FTP handoff/disconnect/hidden state without storing credentials.
- Added configuration registry editors and atomic panel/session-state snapshots.
- Added `docs/ITERATION_15_RELEASE_NOTES.md`, updated the menu tracker and bumped
  the application version to 0.4.0.
- Explicitly documented the remaining parity boundaries: external FTP client,
  report-based tree view, icon-row thumbnail substitute and text-based advanced
  configuration editors.

### 2026-12-08 iteration 16

- Preserved 121/121 menu-command coverage while replacing configuration-only
  placeholders with working startup-loaded button-bar, hotkey and menu-visibility behavior.
- Added executable Riker Commander-internal file associations with safe argument passing and
  operating-system fallback.
- Added on-demand local image thumbnails with a 50 MiB source limit, fallback icons
  and release when leaving thumbnail mode.
- Split internal text comparison from binary comparison and added bounded,
  BOM-aware line-difference reports.
- Restored saved panel directories, display modes and FTP hidden-file preference at startup.
- Added `docs/ITERATION_16_RELEASE_NOTES.md` and bumped the application version to 0.4.1.

### 2026-12-08 iteration 17

- Replaced the two generic property bindings with distinct Total Commander-style
  occupied-space commands and corrected `Ctrl+L` / `Shift+Alt+Enter` shortcuts.
- Added bounded, overflow-safe, permission-tolerant and link-safe filesystem analysis
  with regression tests for size and tree behavior.
- Made Directory tree and Tree view navigable through an indexed directory report.
- Added dedicated keyboard-shortcut help and preserved path-entry focus on `Alt+D`.
- Added `docs/ITERATION_17_RELEASE_NOTES.md` and bumped the application version to 0.4.2.

### 2026-12-08 iteration 18

- Replaced the modal-dialog Quick View shortcut with an embedded preview in the
  inactive panel while retaining F3 as the full viewer dialog.
- Added live selection following and panel-side switching through the file-panel
  mediator, with cancellation of stale preview requests.
- Added bounded 256 KiB text pages, automatic hexadecimal fallback for binary data,
  previous/next paging, and local image previews up to 50 MiB.
- Added resource cleanup, failure reporting, mediator toggle tests and Quick View
  text/binary regression tests.
- Added `docs/ITERATION_18_RELEASE_NOTES.md` and aligned project, macOS bundle and
  central version metadata at 0.4.3.

### 2026-12-08 iteration 19

- Audited every visible action in the supplied Files, Mark, Commands, Net and Show
  screenshots and added `docs/TOTAL_COMMANDER_SCREENSHOT_GAP_TRACKER.md`.
- Added UTF-8 selection-file save/load, including a real open-file picker and support
  for absolute, relative, quoted, CRLF/LF and BOM-prefixed list entries.
- Exposed names, paths, visible details and path+details directly in Mark and aligned
  detail export with the active panel's visible columns.
- Added Commands → Open Desktop Folder and Show → New Folder Tab.
- Raised main-menu coverage to 128/128 command-bound leaves, added codec tests,
  bumped the application version to 0.4.4 and added iteration 19 release notes.

### 2026-12-08 iteration 20

- Added a deliberate second-process search path with `--new-instance`, `--path`,
  and `--search` startup options while preserving the normal single-instance guard.
- Added selected-files-only filtering and completed Mark Newer, Hide Same Files;
  All Files or a directory change restores the normal view.
- Added Windows administrative-share inventory and transactional list-driven
  HTTP/HTTPS/FTP/FTPS downloads with unique destination names and per-item reporting.
- Added a modern UNC/network-path substitute for the obsolete physical PORT transport.
- Added a persistent separate directory navigator and runtime horizontal/vertical
  twin-panel switching without replacing panel view models.
- Raised menu coverage to 135/135 command-bound leaves, closed all screenshot rows
  previously marked Missing, bumped the version to 0.5.0, and added iteration 20 notes.

### 2026-12-08 iteration 21

- Added Total Commander-compatible CRC32/SFV, MD5 and SHA-1 manifest creation and
  verification while retaining SHA-256 and SHA-512.
- Added MIME/Base64, UUE and XXE encoding/decoding with safe embedded-name handling.
- Upgraded Volume Label from a report to an editable, refreshed platform workflow.
- Raised screenshot parity to 56 implemented, 27 partial and 0 missing actions,
  bumped the version to 0.5.1, and added iteration 21 notes.

### 2026-12-08 iteration 22

- Added classic BinHex 4.0/HQX decoding with six-bit, run-length, length and CRC
  validation plus known-vector and corrupted-CRC regression tests.
- Added the persisted Commands → Directory Hotlist workflow and aligned `Ctrl+D`
  with Total Commander while retaining the visual favourites bar.
- Added the screenshot `*v5*` Show preset and explicit Mark, Show and history
  shortcut aliases.
- Raised menu coverage to 137/137 command-bound leaves and screenshot parity to
  59 implemented, 24 partial and 0 missing actions; bumped the version to 0.5.2.

### 2026-12-08 iteration 23

- Replaced the flat separate-tree pane with a recursively lazy volume hierarchy that
  follows the active path and avoids filesystem reparse points.
- Updated Calculate Occupied Space to publish directory sizes into the active panel
  and sort calculated directory entries by size.
- Replaced the single-extension Programs filter with Windows executable/script
  recognition and native Unix execute-bit detection.
- Added the Commands → Background Transfer Manager menu item and a dedicated live
  active/finished transfer surface with progress and cancellation.
- Raised menu coverage to 138/138 command-bound leaves and screenshot parity to
  62 implemented, 21 partial and 0 missing actions; bumped the version to 0.5.3.

### 2026-12-08 iteration 30

- Completed the Riker Commander rename across namespaces, projects, solution, executable, package and deployment metadata.
- Applied the Riker Commander name to all user-facing resources, configuration/storage names, About/title surfaces and platform desktop metadata.
- Added original RC twin-panel PNG/ICO/ICNS assets and selected the light theme by default.
- Aligned all 148 literal menu labels to English Total Commander-style wording without changing the 138 command bindings.
- Added rebranding verification and bumped the version to 0.6.0.

### 2026-12-08 iteration 31

- Replaced the Network Connections platform-folder handoff with an integrated manager.
- Added Windows mapped-resource, Linux network-mount and macOS network-volume discovery.
- Added safe connect, disconnect, refresh and browse operations that delegate credentials to the operating system and never invoke a command shell.
- Added cross-platform parser and command-planning regression tests.
- Raised screenshot parity to 74 implemented, 9 partial and 0 missing actions; bumped the version to 0.6.1.

## Iteration 32 implementation update

- Completed the portable Quick View provider path through ordered `viewer|name|masks|absolute executable` registry entries.
- Added bounded, no-shell provider execution with cancellation, timeout, stdout/stderr quotas, and inline diagnostics.
- Added safe built-in Open XML/OpenDocument text preview without archive extraction, DTD processing, or external XML resolution.
- Raised screenshot parity to 75 implemented, 8 partial and 0 missing actions; bumped the version to 0.6.2.

## Iteration 33 implementation update

- Added ordered `thumbnail|name|masks|absolute executable` providers to the existing plugin registry.
- Added cancellable, no-shell thumbnail execution with one path argument, a 15-second timeout, an 8 MiB image-output limit and a 64 KiB diagnostic limit.
- Added safe fallback for missing, failed, oversized, empty or invalid-image providers.
- Added a thread-safe 128-entry/64 MiB LRU encoded-thumbnail cache keyed by canonical path, size and UTC write time.
- Added regression coverage for provider parsing, argument isolation, LRU eviction, immutable cache reads and source-change invalidation.
- Raised screenshot parity to 76 implemented, 7 partial and 0 missing actions; bumped the version to 0.6.3.

## Iteration 34 implementation update

- Added portable custom-column providers through `content|column name|masks|absolute executable` plugin entries.
- Extended Custom Columns Mode to combine built-in fields with up to four ordered `content:<name>` columns.
- Added cancellable, no-shell execution with one path argument, four-job concurrency, a 5-second timeout, 4 KiB value and 8 KiB diagnostic limits.
- Added a metadata-invalidated 512-entry LRU value cache and blank-cell fallback for unavailable or failed providers.
- Added regression coverage for parsing, selection order/limits, argument isolation and cache eviction/invalidation.
- Raised screenshot parity to 77 implemented, 6 partial and 0 missing actions; bumped the version to 0.6.4.

## Iteration 35 implementation update

- Added backward-compatible FTP profiles that persist a non-secret user name but never a password.
- Added a masked, session-only FTP/explicit-FTPS credential prompt and managed connection test.
- Added authenticated relative and absolute list downloads with exact-authority credential isolation.
- Preserved temporary-file commit, destination collision avoidance, active-panel refresh and per-item reporting.
- Added regression coverage for profile serialization, embedded-credential rejection and cross-origin credential protection.
- Raised screenshot parity to 78 implemented, 5 partial and 0 missing actions; bumped the version to 0.6.5.

## Iteration 36 implementation update

- Replaced prompt-only FTP profile entry with a visual connection manager supporting create, edit, duplicate, delete, validation and atomic persistence.
- Added a managed FTP/explicit-FTPS browser with bounded directory listing, navigation below the configured root, common metadata and hidden-file filtering.
- Added transactional, collision-safe download of the selected remote file into the active local panel while keeping credentials session-only.
- Added regression coverage for profile-field validation, Unix/Windows FTP listing formats, and safe one-segment remote child URI construction.
- Reclassified **FTP New Connection** as implemented; raised screenshot parity to 79 implemented, 4 partial and 0 missing actions; bumped the version to 0.6.6.

## Iteration 37 implementation update

- Replaced external SFTP-client handoff with the managed remote browser and session-only password authentication.
- Added mandatory pinned SHA-256 host-key verification with fail-closed handling for missing, malformed and mismatched keys.
- Added same-authority SFTP support to selected-file and list downloads while preserving transactional commit and credential isolation.
- Updated **FTP Disconnect** to clear all managed FTP/FTPS/SFTP credentials and state without leaving an external process.
- Added regression coverage for SFTP profile persistence, fingerprint validation and safe URI-path decoding.
- Reclassified **FTP Disconnect** as implemented; raised screenshot parity to 80 implemented, 3 partial and 0 missing actions; bumped the version to 0.6.7.

## Iteration 38 implementation update

- Replaced the modal FTP/FTPS/SFTP browser with a remote view hosted directly in the active primary panel position.
- Retained the opposite local panel as the download target and added activation-aware navigation, refresh, F5 download and disconnect controls.
- Wired the Net-menu hidden-file command to the open remote panel so the visible list changes immediately and the preference remains persistent.
- Added regression coverage for hidden-file projection plus remote-panel placement and teardown.
- Reclassified **FTP Connect** and **FTP Show Hidden Files** as implemented; raised screenshot parity to 82 implemented, 1 partial and 0 missing actions; bumped the version to 0.6.8.

## Iteration 39 implementation update

- Replaced the prompt-only network-path substitute for **PORT Connection To Other PC** with a dedicated Server/Client dialog.
- Added a sandboxed authenticated `RIKER-PORT/1` TCP server/client transport with one-time session codes, bounded framed messages, timeouts, metadata listing, download, transactional upload, create-directory, rename and delete primitives.
- Hosted connected peers in the active primary remote-panel position with navigation, refresh, hidden-file filtering, F5 download to the opposite local panel and explicit disconnect.
- Added path containment, encoded-separator, reparse-point and root-deletion protections; access codes are never persisted.
- Added regression coverage for credential/URI validation, authenticated end-to-end file operations and traversal rejection.
- Reclassified **PORT Connection To Other PC** as implemented; raised screenshot parity to 83 implemented, 0 partial and 0 missing actions; bumped the version to 0.6.9.

## Iteration 40 implementation update

- Exposed remote upload, create-directory, rename and delete in the primary FTP/FTPS/SFTP/PORT panel instead of leaving the operations as hidden provider primitives.
- Added `Shift+F5`, `F6`, `F7` and `Delete` remote-panel bindings plus visible controls; F5 remains the remote-to-local download command.
- Added collision-free upload naming, strict one-segment remote-name validation and exact-name delete confirmation.
- Added managed FTP, explicit-FTPS and SFTP mutation transports while reusing the sandboxed PORT provider operations.
- Added regression coverage for remote-name validation/collision allocation and the provider-neutral mutation API against an authenticated loopback PORT server.
- Retained screenshot parity at 83 implemented, 0 partial and 0 missing actions; bumped the version to 0.7.0.
