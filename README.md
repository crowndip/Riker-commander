#Far from complete ...

# Riker Commander

**Riker Commander** is a cross-platform, dual-panel file manager for Windows, Linux, and macOS. Its menu structure, keyboard-first workflows, selection tools, archive operations, directory comparison, and panel behavior intentionally follow the familiar Total Commander model while retaining a portable C#/.NET implementation.

## Build requirements

- .NET SDK 10.0.100 or a compatible .NET 10 feature band
- Avalonia 12.2.1 core/desktop/headless/Fluent packages; the separately released DataGrid package is 12.1.2 (compatible with Avalonia >= 12.1.0)
- Network access to restore NuGet packages on the first build
- Platform-native tools are optional for printing, network-drive management, and packaging

CI also uses Python 3 to verify that enabled menu leaves have commands or explicit two-way `IsChecked` toggle bindings, and that referenced command IDs are defined and dispatched. Run `python -m unittest discover -s scripts -p test_verify_menu_bindings.py` and `python scripts/verify_menu_bindings.py` to check this locally.

**Build App** runs independently on Linux, macOS and Windows; a failure on one platform does not cancel the others.

## First build

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Run the desktop application:

```bash
dotnet run --project src/RikerCommander/RikerCommander.csproj --framework net10.0
```

The produced executable is `riker-commander` (`riker-commander.exe` on Windows).

## Automated dependency security updates

- **Daily dependency security audit** runs at 06:17 UTC (or manually from Actions). It audits direct and transitive NuGet packages, fails for known vulnerabilities of any severity, and also fails if vulnerability information cannot be retrieved. GitHub may delay scheduled runs.
- Dependabot creates NuGet security-fix PRs when GitHub has an advisory and can resolve a patched dependency version. Routine version-update PRs are disabled. The daily audit also reports vulnerabilities that Dependabot cannot automatically fix; these require manual remediation. This automation does not scan or automatically repair application-source vulnerabilities.
- **Merge tested security updates** squash-merges only same-repository Dependabot NuGet PRs with the `security-update` label and changes limited to existing NuGet manifests/lock files. Both **Build App** (Linux, macOS, Windows) and **Windows Build** must finish successfully on the PR's exact current commit. Failed, skipped, pending, missing, or stale checks do not permit merging. Repository protection rules still apply. The merge workflow never checks out PR code.
- The current **Build App** gate excludes the known-failing UI-flow suite; automatic merging therefore does not imply that UI-flow tests passed.

One-time GitHub setup (after pushing these files to the default branch):

1. In **Settings > Advanced Security** (or **Code security and analysis**), enable the dependency graph, Dependabot alerts, and Dependabot security updates. Dependabot security updates react to alerts continuously; the daily schedule is an additional audit, not a delay before fixes can be opened.
2. Create the repository labels `dependencies` and `security-update`; Dependabot's custom labels must already exist for it to apply them.
3. Enable **Allow squash merging** in **Settings > General**. Organization policies must permit the workflows' declared token permissions (`contents: write` and `pull-requests: write` for merging); no personal access token is required.
4. Recommended: protect the default branch with required checks `build (ubuntu-latest)`, `build (macos-latest)`, `build (windows-latest)`, and `build-windows`, and require branches to be up to date. Required human reviews or other protection rules may intentionally prevent unattended merging; no bypass is configured. If workflow/job names change, update the merge workflow's required-check list too.

## File panels and compact controls

- Left-click a file name or another cell to select the row; selected rows use a full-row, theme-aware highlight.
- Ctrl-click toggles individual selections; Shift-click selects a range. A subsequent single click on a selected name starts inline rename; double-click opens the item.
- Menus and configured buttons share the first toolbar row. Drives, favourites, and quick actions share the second, with scrolling for overflowing drive shortcuts.
- Compact navigation, tabs, and bottom action buttons leave most of the window for file listings without hiding commands or reducing file-list text size.
- Startup displays the window before loading the two visible folders. Inactive saved tabs and the hidden directory tree are not scanned. Drive shortcuts are populated afterwards without querying unrelated drives for capacity or filesystem details; space information is refreshed only for drives containing the displayed folders.
- **Mark > Compare Directories** asks how to compare, then replaces marks in both panes with missing or different files without creating a report. By default, equality means the same filename (case-insensitive) and exact byte size; choose filename-only or case-sensitive comparison in the dialog. Dates and contents are ignored. Only files in the current listings are compared, not folders or the parent entry. Marks remain when switching panes; Cancel leaves existing marks unchanged.
- The outlined cursor is independent of marks: arrows/Home/End/Page keys move it without replacing marks; Insert toggles a mark and advances, Space toggles without advancing, and Shift+navigation extends or shrinks a range. Refresh preserves the cursor and surviving visible marks by path. With no marks, file actions use the cursor, never `[..]`. Quick View follows the cursor. Invert Selection changes files only; Shift+Num* includes folders.
- Group selection and custom filtering share include/exclude masks, for example `*.txt;*.log|temp*;secret*`. Group selection also offers directory inclusion and case sensitivity. Plain compact-search text retains substring matching; regex mode remains available. Saved-selection loading updates visible marks; Restore Selection recovers marks before the last bulk selection action. Mark Newer filters and marks missing/newer files or equal-time size differences without a report; Show > All Files restores the listing.
- **F3 / View** opens the viewer. **F4 / Edit** uses **Settings > Editor**: add case-insensitive extension mappings (one extension per row, e.g. `.txt`, `xml` or `*.log`) and a default editor for unmapped extensions and extensionless files. Existing editor settings remain the default. Enter executable paths or command names only, without arguments or quotes. With a blank default, Windows tries Notepad++ on PATH and in its standard Program Files locations; Linux/macOS try `gedit`, then `kate`. If none is installed, an explicit error asks you to configure an editor. Each selected file is passed separately as one absolute-path argument without a shell; folders are ignored. **Shift+F4** instead opens each file in its desktop-associated application, bypassing editor settings and Riker Commander's internal associations. Archive/remote panes do not fall back to hidden local files.
- **F5 / Copy**, **F6 / Move/Rename** and **Shift+F5 / Copy in same panel** share one destination/Browse/name-mask dialog and queued transfers. F5/F6 default to the opposite directory; Shift+F5 defaults to the source directory. Rename one item explicitly or use wildcard name/extension masks for multiple items. Missing destination folders are created only after confirmation; case-only F6 renames use a dedicated in-place temporary-name/rollback path, not copy/delete. Folders include their contents and empty subfolders. Menus, bottom buttons and row context menus share the same workflow.
- Cancel leaves files untouched. Sources and destinations remain captured if panes switch while a dialog is open. Invalid/self/descendant/duplicate destinations and unsafe link aliases are rejected. Queued conflicts follow the chosen policy instead of silently overwriting; skipped or failed moves retain their sources. Full TC transfer options and cross-provider parity are not claimed.
- **Cut / Copy / Paste** uses platform clipboard files. On Windows, Preferred DropEffect communicates move versus copy, including incoming external cut payloads; a successful cut clears only the unchanged payload. Missing sources, unsafe destinations and provider-incompatible actions fail explicitly. Native Explorer round-trip acceptance remains manual; automated tests use an isolated headless clipboard.
- **Alt+F7 / Search**, the search toolbar button and menu open a dedicated advanced-search dialog: include/exclude name masks, streamed text matching, size/date/attribute criteria, and read-only ZIP/7z search. Results support viewing, going to the source folder and showing matching local files in the original pane. Cancellation, skipped entries and scan limits are explicit. Default limits are 10,000 hits, 512 MiB content per local file, 64 MiB per archive entry, 2 GiB per archive and 100,000 archive entries; archive viewing is capped at 32 MiB. UTF-8 and UTF-16/32 text are supported; nested archives, legacy encodings and plugin search remain limitations.
- In **Command > Search**, enable **Search inside SQLite databases (read-only)** to search **Containing text** across user-table values (literal substring, honoring Match case; no full-text index required). SQLite files are detected by their header regardless of extension. Each matching table produces one result with the database file path, a **Table** column and a column/value preview. **View** opens that table read-only; **Go to** selects the database and **Panelize** includes each database only once. File-name, size, date and attribute filters apply to the database file. NULLs, BLOBs, views and system/shadow tables are excluded; SQLite table search does not enter archives. Databases larger than the local-content limit (512 MiB by default) are skipped with a warning; unreadable tables/databases and cancellation are reported. This scans table data rather than database bytes or SQL definitions and does not create an index or modify the database.
- Network-path exports resolve Windows mapped drives to UNC. All-columns exports include enabled provider columns, calculated directory sizes and empty cells.
- **Configuration > Save Position** persists normal window bounds and maximized state. Startup restores the newest valid saved geometry and keeps it within an available monitor's working area.
- Supported remote menu/basic-button actions dispatch to the remote pane. Unsupported local actions are rejected explicitly rather than operating on hidden local files; local-to-remote transfers still use the remote pane's upload controls.
- Double-click a ZIP or 7z archive, or select it and press Enter, to browse its contents in the same pane without extracting it. Open archive folders with Enter or double-click; `[..]`/Backspace goes up and returns to the local folder from the archive root. Escape or Close also returns immediately.
- Archive browsing is intentionally read-only; add/modify/delete and pack-back are out of current scope. Use Ctrl-click to toggle files/folders, Shift-click to select a range, or Ctrl+A to select all, then press F5 (Copy) or Extract selected to unzip the selection into a destination you confirm (default: the other pane). Selected folders include their complete contents recursively, including empty folders; the parent row is never extracted. Items from the current archive folder land directly in the destination, without recreating their ancestor folders. The selection is extracted in one batch; if any selected destination already exists, the batch is cancelled before copying anything. Existing items are never overwritten. Press F3 to view a file in the archive (up to 32 MiB, via a temporary read-only copy that is deleted afterwards). Local file-operation toolbars and shortcuts are disabled while the archive pane is active; Tab switches panes and Ctrl+Tab switches tabs. Transfer progress remains available. Use Open With on a local archive for an external application. Existing remote features are retained, but remote-transfer enhancements are deferred.
- Double-click a SQLite database (`.db`, `.sqlite`, `.sqlite3`, `.db3`, `.s3db`, `.sl3` with a SQLite header), or select it and press Enter, to browse it in the same pane. The root lists Tables, Views, Indexes and Triggers folders; Enter or double-click only navigates folders. Select an object and press F3 (View) to open a read-only viewer with the rows in pages of 200 and the SQL definition (indexes and triggers show only their SQL). Refresh is Ctrl+R. The SQLite viewer can be resized and maximized. In the table/view viewer, click a column header to sort the entire table in SQLite (before the 200-row page is selected); click again to reverse ascending/descending order. Sorting returns to the first page, remains active when paging or reloading, and is indicated by [ASC]/[DESC] in the header. SQLite's native value types and collation determine ordering, rather than the formatted display strings. The database is opened with a read-only connection and `query_only`, so it is never modified; NULLs, BLOB sizes and truncated long text are shown instead of raw values.
- **Help > Not yet implemented** opens a high-level list of remaining features inside Riker Commander, replacing the former Total Commander website link.

### Extending virtual panes

Virtual pane providers implement `IVirtualPanelProvider` and register a view template in `FilesPanelView`. The shared `VirtualPanelHost` supplies parent/close navigation, path, loading indicator, status, buttons and shortcut routing. A viewer exposes an ordered `IVirtualPanelViewModel.Actions` list of `VirtualPanelAction` definitions (label, command and optional typed key gesture). The same definition drives the button caption and keyboard action; unsupported actions are omitted, not inherited from the archive viewer. Buttons and shortcuts respect command availability and are disabled during loading. Enter navigates, Backspace goes to the parent, and Escape closes the pane. Unsupported file-operation keys remain guarded by the read-only pane. Archive actions are View (F3), Refresh and Extract selected (F5); SQLite actions are View (F3) and Refresh (Ctrl+R).

## Product identity

Version 0.7.0 retains the complete **Riker Commander** identity and hosts managed FTP/FTPS/SFTP and direct-peer sessions in either primary file-panel position:

- `RikerCommander.*` namespaces, projects, assemblies, and test projects;
- `RikerCommander.sln` solution and updated project references;
- `riker-commander` executable and Linux desktop identity;
- Riker Commander window title, About dialog, localized resource values, logs, database, configuration storage, temporary-file prefixes, and deployment assets;
- new RC two-panel application icon in PNG, ICO, and ICNS formats;
- light theme selected by default to remain visually close to the supplied Total Commander reference.
- Windows mapped-resource, Linux network-mount and macOS network-volume discovery, with connect/disconnect/refresh/browse workflows and OS-owned authentication;
- ordered external Quick View providers with no-shell argument isolation, cancellation, execution/output limits, and inline failure reporting;
- built-in, non-extracting text preview for modern Microsoft Office and OpenDocument packages.
- ordered external thumbnail providers for PDF, video, document and organization-specific formats, with no-shell execution and bounded binary output;
- a 128-entry/64 MiB LRU encoded-thumbnail cache invalidated by source size and modification time.
- up to four ordered `content` provider columns with Total Commander-style masks, cancellation, process/output limits, and metadata-aware caching.
- credential-free FTP/FTPS profiles with optional user names and a password-masked, session-only credential prompt;
- authenticated relative and absolute FTP/FTPS list downloads with exact-origin credential isolation and transactional temporary files.
- visual create/edit/duplicate/delete management for credential-free FTP/FTPS/SFTP profiles with atomic persistence;
- managed FTP/explicit-FTPS directory listing, navigation, hidden-file filtering, metadata and collision-safe selected-file downloads to the active local panel.
- managed SFTP directory browsing and list downloads with mandatory pinned SHA-256 host-key verification and session-only passwords.
- in-place FTP/FTPS/SFTP panel navigation with live main-menu hidden-file changes, opposite-panel download targeting, collision-safe upload, remote create-directory/rename/delete controls, refresh, parent navigation and explicit disconnect.
- a Total Commander-style **PORT Connection To Other PC** server/client dialog backed by a sandboxed, authenticated TCP peer protocol for current systems;
- session-only one-time access codes, traversal/reparse-point protection, bounded messages and operations, remote metadata/navigation, F5 download, and tested upload/rename/delete/directory primitives.

All 139 main-menu leaves are command-bound. Historical screenshot trackers record 83 usable actions; these counts do not establish full Total Commander compatibility. The compatibility tracker records scoped ratings, delivered batches, remaining differences and targeted validation. The latest local-workflow batch adds clipboard move intent, shared queued transfers, independent cursor/marks, include/exclude filtering, advanced search, a duplicate-file finder and the in-app backlog. Full Total Commander option, plugin and provider parity is not claimed; side-by-side and native integration acceptance remain outstanding. See:

- [`docs/TOTAL_COMMANDER_COMPATIBILITY_TRACKER.md`](docs/TOTAL_COMMANDER_COMPATIBILITY_TRACKER.md) - per-item ratings, evidence, remaining gaps and suggested priorities
- [`docs/TOTAL_COMMANDER_FULL_IMPLEMENTATION_TRACKER.md`](docs/TOTAL_COMMANDER_FULL_IMPLEMENTATION_TRACKER.md) - execution tracker for full product-level Total Commander parity; menu items with remaining gaps are prefixed with `*`. Select Include partial or All in Settings > Appearance to show them if your menu filter hides partial actions.
- [`docs/MENU_FEATURE_TRACKER.md`](docs/MENU_FEATURE_TRACKER.md)
- [`docs/TOTAL_COMMANDER_SCREENSHOT_GAP_TRACKER.md`](docs/TOTAL_COMMANDER_SCREENSHOT_GAP_TRACKER.md)
- [`docs/ITERATION_33_RELEASE_NOTES.md`](docs/ITERATION_33_RELEASE_NOTES.md)
- [`docs/ITERATION_34_RELEASE_NOTES.md`](docs/ITERATION_34_RELEASE_NOTES.md)
- [`docs/ITERATION_35_RELEASE_NOTES.md`](docs/ITERATION_35_RELEASE_NOTES.md)
- [`docs/ITERATION_36_RELEASE_NOTES.md`](docs/ITERATION_36_RELEASE_NOTES.md)
- [`docs/ITERATION_37_RELEASE_NOTES.md`](docs/ITERATION_37_RELEASE_NOTES.md)
- [`docs/ITERATION_38_RELEASE_NOTES.md`](docs/ITERATION_38_RELEASE_NOTES.md)
- [`docs/ITERATION_39_RELEASE_NOTES.md`](docs/ITERATION_39_RELEASE_NOTES.md)
- [`docs/ITERATION_40_RELEASE_NOTES.md`](docs/ITERATION_40_RELEASE_NOTES.md)
- [`docs/ITERATION_41_RELEASE_NOTES.md`](docs/ITERATION_41_RELEASE_NOTES.md)
- [`VALIDATION_REPORT.md`](VALIDATION_REPORT.md)

## Packaging

Platform scripts are under [`scripts/`](scripts/). The macOS bundle uses `logo.icns`; Windows and Avalonia use `logo.ico`/`logo.png`; Linux uses `riker-commander.desktop`.

Linux workflows and the Debian/RPM scripts use the project's existing `Packaging.Targets` MSBuild targets, without installing `dotnet-deb`/`dotnet-rpm` or generating local build-property files. From `src/RikerCommander` on Linux, run:

```bash
dotnet publish --configuration Release --framework net10.0 -t:CreateDeb
dotnet publish --configuration Release --framework net10.0 -t:CreateRpm
```

The explicit framework is required because the project declares `TargetFrameworks`. Packages are written to `bin/Release/net10.0`.

## Licensing and provenance

Riker Commander is a renamed and substantially extended fork of the open-source Camelot file manager. The original project and authors remain acknowledged in [`NOTICE.md`](NOTICE.md). The source remains distributed under [`LICENSE.md`](LICENSE.md).
