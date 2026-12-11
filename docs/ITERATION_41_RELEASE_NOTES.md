# Riker Commander iteration 41 release notes

Version: **0.7.0**  
Date: **2026-12-09**

## Scope

Iteration 41 migrates the complete iteration 40 source tree from Avalonia 0.10.18 to the Avalonia 12 generation while preserving the implemented file-manager feature set. The migration is intentionally limited to framework/API compatibility; it does not remove or redesign product features.

## Package baseline

| Package | Iteration 40 | Iteration 41 | Reason |
|---|---:|---:|---|
| Avalonia | 0.10.18 | **12.2.1** | Requested framework update |
| Avalonia.Desktop | 0.10.18 | **12.2.1** | Desktop platform runtime |
| Avalonia.Headless | 0.10.18 | **12.2.1** | UI-test platform |
| Avalonia.Themes.Fluent | not referenced | **12.2.1** | Avalonia 11+ no longer bundles a desktop theme |
| Avalonia.Controls.DataGrid | 0.10.18 | **12.1.2** | Latest published DataGrid; it supports Avalonia >= 12.1.0 and no 12.2.1 DataGrid package is published |
| Avalonia.Diagnostics | 0.10.18 | removed | Package was removed in Avalonia 12 |
| Avalonia.ReactiveUI | 0.10.18 | replaced | Legacy package is not published for Avalonia 12 |
| ReactiveUI.Avalonia.Reactive | not referenced | **12.1.9** | Current ReactiveUI/System.Reactive integration compatible with Avalonia 12 |

## Framework compatibility work

- Added the standalone Fluent theme and the Fluent DataGrid theme.
- Kept reflection bindings enabled for the migrated legacy XAML (`AvaloniaUseCompiledBindingsByDefault=false`) so the first framework migration does not silently change binding behavior.
- Converted all XAML code-behind classes to source-generator-compatible partial classes and removed hand-written `InitializeComponent` loaders.
- Replaced `Items="{Binding ...}"` with `ItemsSource="{Binding ...}"` throughout the UI.
- Removed obsolete `ItemsPresenter` template bindings and the removed `VirtualizationMode` property.
- Replaced removed `IControl`, `IVisual`, and `IBitmap` contracts with `Control`, `Visual`, and `IImage`.
- Replaced legacy file/folder dialogs with `StorageProvider` picker APIs.
- Replaced the application-global clipboard and `DataObject` APIs with `TopLevel.Clipboard`, `IAsyncDataTransfer`, and storage-item APIs.
- Reworked file, tab, and favorite-directory drag-and-drop to use typed `DataFormat<T>`, `DataTransfer`, and `DoDragDropAsync`.
- Updated headless keyboard simulation to use `TopLevel.KeyPress` and `TopLevel.KeyRelease`.
- Removed the obsolete diagnostics attachment and configured Fluent theme variants through `RequestedThemeVariant`.
- Updated ReactiveUI application setup to the current builder callback API.

## Feature preservation and traceability

The iteration 40 implementation baseline remains present:

- dual local file panels, tabs, history, favorites, selection and keyboard-first navigation;
- copy, move, rename, delete/trash, create, link, comparison, synchronization and persistent transfer-queue workflows;
- archive browsing, pack, extract, selective extract and archive testing;
- search, multi-rename, checksums, viewer, Quick View, thumbnails, content columns and print workflows;
- OS-aware drive, network-resource, association and configuration behavior;
- managed FTP, explicit FTPS and pinned-host-key SFTP browsing and transfers;
- authenticated PORT peer browsing and provider-neutral upload/download/create/rename/delete controls;
- all **138/138** main-menu leaves remain command-bound;
- all **83/83** tracked Total Commander screenshot actions remain classified Implemented, with **0 Partial** and **0 Missing**.

The authoritative feature details remain in:

- `docs/MENU_FEATURE_TRACKER.md`
- `docs/TOTAL_COMMANDER_SCREENSHOT_GAP_TRACKER.md`
- `docs/FEATURE_GAPS_AND_IMPLEMENTATION.md`

## Validation performed in this iteration

- Parsed all XML/XAML/project/property/targets files.
- Checked every XAML `x:Class` against a partial source class.
- Checked generated named-field collisions.
- Re-ran the menu binding audit: 138 leaves, 138 command-bound, 0 disabled.
- Re-ran the identity/resource/project-reference verification.
- Checked all C# source files for readable UTF-8 and balanced lexical delimiters.
- Confirmed all 33 solution projects and all 65 project-to-project references are present.
- Confirmed no generated `bin`, `obj`, `.vs`, `.git`, or test-result directories are included.

## First compilation

A .NET SDK/compiler is not installed in the transformation environment, and binary SDK/package downloads are blocked there. Therefore restore, compilation, and test execution could not be run in this iteration. The complete source is prepared for its first compilation with:

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Target: .NET SDK 10.0.100 / `net10.0`.

## Follow-up risks for the first build

- Avalonia 12 is a two-major-version migration from the original 0.10 code. Any remaining compiler diagnostics should be treated as migration defects, not as intentional feature removals.
- `Avalonia.Controls.DataGrid` is deprecated upstream and currently lags the core framework at 12.1.2. It remains compatible by its declared dependency (`Avalonia >= 12.1.0`), but a future TableView/TreeDataGrid migration should be planned separately.
- End-to-end platform and remote-provider tests still require Windows, Linux and macOS runners plus reachable FTP/FTPS/SFTP/PORT peers.
