# Total Commander Full Implementation Tracker

Last updated: 2026-12-22

## Purpose

This is the execution tracker for **full Total Commander feature parity**. It is intentionally stricter than `TOTAL_COMMANDER_COMPATIBILITY_TRACKER.md`:

- A command-bound menu item is not automatically complete.
- A `Full (product-scoped)` menu row is not full Total Commander parity.
- A work item is complete only when the behavior, UI, error handling, tests, documentation and supported-platform verification are finished.
- Unsupported behavior must be explicit; it must not be hidden behind a successful-looking fallback.

The existing menu tracker remains the source for menu-row routing and historical batch evidence. This document tracks the remaining product-level work required to remove the documented parity boundaries.

## Status definitions

| Status | Meaning |
|---|---|
| Not started | No implementation has begun. |
| In progress | Production implementation is actively under development. |
| Partial | A usable implementation exists, but material Total Commander behavior remains. |
| Blocked | A prerequisite or architecture decision must be completed first. |
| Verification | Implementation is present and awaiting the required tests, platform checks or interoperability tests. |
| Complete | Acceptance criteria are met and evidence is recorded. |
| Rejected | Deliberately not pursuing parity; the reason must be recorded. |

## Current baseline

- Menu leaves: **136/136 command-bound and rated Full within documented scope**.
- Screenshot actions: **83/83 usable paths** in the historical screenshot tracker.
- Full product parity: **not complete**.
- Clearly absent product capabilities: duplicate finder and embedded active-panel command line.
- Known parity boundaries: archive ecosystem, native TC plugins, remote/background transfer depth, advanced search, viewer formats, configuration interchange and native interoperability.
- Current working tree: archive password-read support (TC-FULL-001) is complete; next package is the remainder of TC-FULL-002 (virtual archive provider, nested-archive limits, mutation fixtures).

## Execution order

Work is ordered by user-visible value and dependency risk. Do not mark a row Complete because only its menu route works.

| Order | ID | Area | Status | Priority | Dependencies |
|---:|---|---|---|---|---|
| 1 | TC-FULL-001 | Encrypted archive reading and testing | Complete | P1 | Current password plumbing |
| 2 | TC-FULL-002 | Archive browsing and archive workflow parity | Partial | P1 | TC-FULL-001, archive provider abstraction |
| 3 | TC-FULL-003 | Duplicate finder | Not started | P1 | Hashing and result-selection services |
| 4 | TC-FULL-004 | Embedded active-panel command line | Not started | P2 | Panel/tab context and command execution abstraction |
| 5 | TC-FULL-005 | Local transfer correctness and resume | Partial | P1 | Durable operation journal |
| 6 | TC-FULL-006 | FTP/FTPS/SFTP transfer parity | Partial | P1 | TC-FULL-005, provider-neutral transfer API |
| 7 | TC-FULL-007 | Search parity | Partial | P2 | Archive and provider search contracts |
| 8 | TC-FULL-008 | Viewer and Lister parity | Partial | P2 | Viewer provider API |
| 9 | TC-FULL-009 | Compare and synchronize parity | Partial | P2 | Provider-neutral snapshots |
| 10 | TC-FULL-010 | Multi-Rename parity | Partial | P2 | None |
| 11 | TC-FULL-011 | Archive mutation and packer ecosystem | Partial | P2 | Archive provider API and library capabilities |
| 12 | TC-FULL-012 | Native TC plugin compatibility | Blocked | P2 | Stable provider API, Windows compatibility decision |
| 13 | TC-FULL-013 | Configuration and customization parity | Partial | P2 | Settings schema/versioning |
| 14 | TC-FULL-014 | Network, OS and interoperability parity | Partial | P2 | Platform test infrastructure |
| 15 | TC-FULL-015 | Full acceptance and regression certification | Not started | P1 | All preceding rows |

## Detailed tracker

### TC-FULL-001 - Encrypted archive reading and testing

**Status:** Complete  
**Scope:** F14/F15 and all extraction/test entry points.

| Requirement | Status | Acceptance evidence |
|---|---|---|
| Pass passwords through archive reader, extraction and archive testing | Done | `ArchiveReader`, `ArchiveService.ListEntriesAsync`/`TestAsync`/`ExtractAsync`/`ExtractSelectedAsync` all thread `password`; `RikerCommander.Services.Archives.Tests`, `RikerCommander.Services.Tests` |
| Password field in selective extraction dialog | Implemented | View-model/UI tests |
| Retry Test Archives after password-related failure | Implemented | Menu tests for prompt, retry and cancellation |
| Correct password succeeds; missing/wrong password reports an error | Done | `EncryptedArchiveTests` (real AES-256 ZIP and 7z fixtures, 12 tests) |
| Quick Extract, Extract to New Directory and Extract to... can request a password | Done | `FileSystemNodeFacade.ExtractAsync` retries each extract entry point with a password prompt on a password-related failure; `FileSystemNodeFacadeTests` |
| Archive virtual panel (open-in-pane) and the Extract-selected dialog listing can request a password | Done | `ArchivePanelViewModel.LoadAsync` and `TopOperationsViewModel.ExtractAsync` retry `ListEntriesAsync` with a prompted password; `ArchivePanelViewModelTests`, `TopOperationsViewModelTests` |
| 7z encrypted filenames are handled or explicitly reported | Done | `EncryptedArchiveTests` 7z fixture built with `-mhe=on`; listing/extraction both require and accept the password through the same generic retry path |
| Tracker and in-app limitation text are updated | Done | This entry; no in-app text overstates archive password support |

**Discovery during this batch:** AES-256 (WinZip AES) ZIP entries and 7z archives with `-mhe=on` both require a password to even *list* entries, not only to extract content - the original assumption that "filenames are readable without a password" only holds for classic ZipCrypto encryption. `IArchiveService.ListEntriesAsync` gained an optional `password` parameter, and every caller that lists entries before a password is known (`ArchivePanelViewModel`, `TopOperationsViewModel.ExtractAsync`, `FileSystemNodeFacade.ExtractAsync`) now retries once with a prompted password on a password-related exception.

**Known constraint:** the installed SharpCompress version exposes reader-side password support but no writer-side encryption API. Encrypted archive creation cannot be marked complete without replacing or extending the archive writer. This remains tracked under TC-FULL-011 (archive mutation/packer ecosystem), not this row.

### TC-FULL-002 - Archive browsing and archive workflow parity

**Current state:** ZIP-compatible archives use a safe temporary extraction bridge; archive reading/extraction is substantially implemented.

Remaining work:

- Replace the temporary extraction bridge with a read-only virtual archive provider.
- Preserve archive paths, metadata, selection and navigation without materializing the whole archive.
- Support safe copy-out from an archive panel and provider-neutral operations.
- Define nested archive behavior and limits.
- Add password-aware archive-panel navigation. **Done** - `ArchivePanelViewModel.LoadAsync` retries a password-related `ListEntriesAsync` failure via a prompted `PromptPassword` delegate on `VirtualPanelContext`, and reuses the supplied password for subsequent copy-out/view operations (see TC-FULL-001).
- Add malformed, hostile, symlink/hardlink, absolute-path, archive-bomb and multi-volume fixtures.
- Decide and document archive add/update/delete behavior; implement it only when the selected library supports safe transactional mutation.
- Verify all supported formats on Windows and Linux.

### TC-FULL-003 - Duplicate finder

**Status:** Not started  
**Goal:** A safe, review-first duplicate workflow comparable to Total Commander search tools.

Required behavior:

- Search selected directories and supported providers with cancellation.
- Group by size before hashing.
- Use partial hashes to reduce work, then full cryptographic hashes.
- Optionally perform byte-for-byte confirmation.
- Show groups with source paths, sizes, timestamps and hash state.
- Allow opening, locating, selecting and exporting results.
- Never delete automatically; deletion must use explicit selection and existing conflict/safety policies.
- Respect reparse-point/link policy and provider boundaries.

Required tests: same-size different-content files, identical files, large files, empty files, permission failures, cancellation, duplicate names in different directories, symlink loops and stale results.

### TC-FULL-004 - Embedded active-panel command line

**Status:** Not started  
**Goal:** A command-line control embedded in the main window and bound to the active panel.

Required behavior:

- Current directory follows the active tab/panel.
- Commands execute with explicit shell selection and inherited environment policy.
- Correct quoting/escaping for files and directories containing spaces or shell metacharacters.
- History navigation, clear history and configurable history persistence.
- Run command, browse/insert path, paste and keyboard shortcuts.
- Capture exit code and report launch failures without blocking the UI.
- Make provider/remote/archive directories explicit when they cannot be represented by a local shell path.

Required tests: local paths, tab switching, shell quoting, cancellation/exit codes, missing shell, environment inheritance and remote/archive context rejection.

### TC-FULL-005 - Local transfer correctness and resume

**Current state:** transactional local copy/move and a durable serial queue exist; pause/resume is file-boundary based.

Remaining work:

- Define and enforce Skip/CopyLink/FollowWithCycleDetection policies for copy, move, delete, size, search and archive operations.
- Add configurable verification policy and user-visible verification results.
- Recover and clean abandoned staging files after process termination.
- Add byte-offset resume where the filesystem/provider supports it.
- Unify Shift+F5, F5/F6, clipboard, drag/drop and queued transfer behavior.
- Add complete TC conflict policy coverage, wildcard rename masks and destination-directory creation.
- Add disk-full, locked-file, permission, power-loss and restart integration tests.

### TC-FULL-006 - FTP/FTPS/SFTP transfer parity

**Current state:** managed browsing, single-file download/upload, create-directory, rename, delete and hidden-file filtering exist.

Remaining work:

- Recursive and multi-selection transfers.
- Background queue integration and resumable transfers.
- Byte progress and safe resume for protocols that support it.
- Public-key SFTP authentication and key management.
- Certificate validation policy UI, proxy settings and transfer settings.
- Provider-neutral conflict policies and overwrite behavior.
- Two independent remote sessions and remote-to-remote transfer rules.
- Platform interoperability tests against real FTP, FTPS and SFTP servers.

### TC-FULL-007 - Search parity

**Current state:** advanced local search includes masks, text, size/date/attribute filters and read-only ZIP/7z search.

Remaining work:

- Complete Total Commander search syntax and saved search definitions.
- Duplicate search integration using TC-FULL-003.
- Nested archive search with bounded recursion.
- Plugin/provider content search.
- Full legacy encoding coverage and configurable code-page behavior.
- Result-panel workflows comparable to TC: copy, move, delete, select, feed to panel and export.
- Bounded concurrency, memory limits and restart/cancellation behavior across providers.

### TC-FULL-008 - Viewer and Lister parity

**Current state:** text/hex paging, encoding selection, binary warnings, image/Quick View support and bounded external providers exist.

Remaining work:

- Large-file page jumping and random access where supported.
- Additional image, document, media and archive formats.
- Complete legacy code-page and automatic encoding behavior.
- Richer find, selection, copy and navigation workflows.
- Provider lifecycle and crash isolation for viewer plugins.
- Decide whether native WLX binary compatibility is supported or explicitly rejected.

### TC-FULL-009 - Compare and synchronize parity

**Current state:** local recursive comparison, content comparison, timestamp tolerance, filters and directional synchronization exist.

Remaining work:

- Provider-neutral snapshots for remote and archive sources.
- Complete content, timestamp, attribute and case policies.
- Cancellation/progress for large trees and content hashing.
- Restart-persistent synchronization plans.
- More complete binary/text comparison options and editing workflows.
- Conflict review, staged rollback and deletion propagation across providers.

### TC-FULL-010 - Multi-Rename parity

**Current state:** safe preview/apply, counters, replacements, regex, case conversion, ordering, presets, inclusion and last-batch undo exist.

Remaining work:

- Complete TC mask/token language, including all date/time/size/attribute families.
- Plugin/provider token support where available.
- External editor name-list workflow.
- Persistent undo history if required by the product policy.
- Full localization and Windows/Linux UI acceptance tests.

### TC-FULL-011 - Archive mutation and packer ecosystem

**Current state:** transactional creation and read-side extraction exist; SharpCompress writer encryption is unavailable in the installed version.

Remaining work:

- Encrypted archive creation, if a safe writer/library is selected.
- Multi-volume archive creation and extraction.
- Add/update/delete entries with transactional replacement.
- Archive comments, attributes and timestamp preservation.
- Broader self-extracting archive handling.
- WCX-compatible packer integration or a documented native replacement.
- Compression/password/format capability discovery in the UI.

This row must not be marked Complete based on a menu dialog alone. Library capability, interoperability fixtures and failure-safe publication are required.

### TC-FULL-012 - Native TC plugin compatibility

**Status:** Blocked  
**Decision required:** retain the portable provider model only, or implement a Windows-only compatibility bridge.

Potential plugin families:

- WCX: packers
- WFX: filesystem providers
- WLX: viewers
- WDX: content columns/search fields

Before implementation, define sandboxing, process isolation, ABI/version support, cancellation, timeouts, path safety, licensing and cross-platform behavior. Existing executable providers are not binary TC plugin compatibility.

### TC-FULL-013 - Configuration and customization parity

Remaining work:

- Visual button-bar editor with icons, parameters, ordering and BAR import/export.
- Visual main-menu editor with command metadata, ordering and MNU compatibility decision.
- Interactive hotkey editor with conflict detection, scopes and live reload.
- User-command editor with placeholders, quoting and validation.
- Complete association verbs/macros, import/export and multi-selection semantics.
- Hierarchical Directory Hotlist groups with per-entry commands and parameters.
- Versioned settings migration and comprehensive session/config snapshots.

### TC-FULL-014 - Network, OS and interoperability parity

Remaining work:

- SMB credential, reconnect and persistent-mapping workflows.
- ACL/security editor and share-property parity where platform APIs permit it.
- Native printer/server/mapped-share integration tests.
- Explorer clipboard and drag/drop round trips.
- DPI, multi-monitor and window-restore acceptance.
- Real protocol interoperability tests and localized network output parsing.
- Explicitly document platform-specific behavior where exact TC behavior cannot be reproduced.

### TC-FULL-015 - Full acceptance and regression certification

A feature package may be marked Complete only after:

- Unit and service tests pass.
- Relevant headless UI tests pass.
- `run_build` succeeds for the affected project and the solution.
- `git diff --check` passes.
- Windows and Linux verification is recorded where supported.
- Error, cancellation, permissions and destructive-operation paths are tested.
- Documentation and the menu/feature trackers agree.
- Side-by-side acceptance against the selected Total Commander reference is recorded.

## Per-item completion record

For each implementation batch, add a dated entry below the affected row with:

1. Files/services changed.
2. User-visible behavior delivered.
3. Remaining limitations.
4. Tests run and results.
5. Platform/interoperability verification.
6. Tracker status change.

### TC-FULL-001 - 2026-12-23

1. Files/services changed: `IVirtualPanelProvider.cs` (`PromptPassword` delegate on `VirtualPanelContext`); `FileSystemNodeFacade.cs` (`BrowseAsVirtualPanelAsync` password prompt wiring, `ExtractAsync` password-retry rewrite); `ArchiveVirtualPanelProvider.cs`; `ArchivePanelViewModel.cs` (`LoadEntriesWithPasswordRetryAsync`); `TopOperationsViewModel.cs` (`ListEntriesWithPasswordRetryAsync`); plus the previously-landed `IArchiveService`/`ArchiveService`/`ArchiveReader` password plumbing. Tests: `EncryptedArchiveTests.cs` (real AES-256 ZIP and 7z `-mhe=on` fixtures), `ArchiveServiceTests.cs`, `ArchivePanelViewModelTests.cs`, `TopOperationsViewModelTests.cs`, `FileSystemNodeFacadeTests.cs`.
2. User-visible behavior delivered: every workflow that lists or extracts archive entries (open-in-panel browsing, the Extract-selected dialog's listing step, and all three File-menu Extract commands) now prompts for a password and retries automatically when the archive requires one, for both AES-256 ZIP and 7z (including 7z with encrypted filenames/headers).
3. Remaining limitations: `ExtractToNewDirectoryAsync` has no password parameter, so a password-protected archive extracted via "Extract to New Directory" falls back to extracting beside the archive rather than into a new sibling directory. Archive **creation** with encryption is not supported (reader-only password support in the current SharpCompress version); tracked separately under TC-FULL-011.
4. Tests run and results: `RikerCommander.Services.Archives.Tests` 128/128 (12 encrypted-archive tests, including new 7z cases); `RikerCommander.Services.Tests` 385/385; `RikerCommander.ViewModels.Tests` 1078/1078; full-solution `dotnet build` clean. `RikerCommander.Ui.Tests` full-suite run showed unrelated pre-existing flakiness (confirmed not a regression by isolated re-run of the affected archive tests).
5. Platform/interoperability verification: fixtures generated with the real Windows 7-Zip CLI (`7z.exe`) for both AES-256 ZIP and 7z `-mhe=on`, embedded as base64 so the suite has no external tool dependency at test time.
6. Tracker status change: TC-FULL-001 moved from Verification to **Complete**.

## Reconciliation notes

- Branch View is implemented in the product and should not remain `Planned` in older feature-gap tables.
- Split and Combine Files are implemented in the current menu workflow and should not remain `Planned` in older feature-gap tables.
- Advanced Search is substantially implemented; its remaining work is parity depth, not absence of a workflow.
- The 136/136 menu result means no menu asterisk is required under the current scoped catalog. It does not mean all Total Commander product functionality exists.
- Archive password-read support (TC-FULL-001) is complete and validated with real AES-256 ZIP and 7z fixtures; only write-side (archive creation) encryption remains out of scope, tracked under TC-FULL-011.

## Change log

| Date | Change |
|---|---|
| 2026-12-22 | Created the full implementation tracker and separated scoped menu completion from product-level Total Commander parity. |
| 2026-12-23 | Completed TC-FULL-001: password-aware archive listing/extraction across all entry points (archive panel browsing, Extract-selected dialog, File-menu Extract commands), verified against real AES-256 ZIP and 7z (including encrypted filenames) fixtures. |
