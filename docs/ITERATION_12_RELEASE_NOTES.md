# RikerCommander 0.3.7 — iteration 12 menu integration

## Summary

Iteration 12 turns the Total Commander-style menu from a mostly visual
prototype into an integrated command surface. Existing production operations
are reused instead of duplicated, active-panel routing is resolved at command
execution time, missing selection/navigation behavior is implemented, and
unsupported product areas are explicitly disabled.

## Delivered

- Added a stable `MenuCommandIds` command registry and asynchronous menu
  dispatcher.
- Integrated 61 actionable menu leaves across Files, Mark, Commands, Show,
  Configuration, and Help.
- Added select all/none/invert/by-extension and save/restore selection.
- Added directory root, recursive branch view, all-files reset, and reverse-sort
  commands.
- Added panel-directory swap and equalize operations.
- Added copy-name/path/column exports to clipboard or text file.
- Added cut intent with safe move-on-paste while keeping OS clipboard contents
  usable.
- Fixed both broken context-menu Paste command paths.
- Added Total Commander-style global shortcuts for F3–F8, Alt+Enter, Alt+F5,
  Alt+F7, Alt+F9, Ctrl+A, Ctrl+B, Ctrl+Q, Ctrl+R, and Ctrl+U.
- Added `docs/MENU_FEATURE_TRACKER.md`; all 60 backend-dependent items that are
  not yet implemented are visibly disabled rather than clickable no-ops.

## Build

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

The repository pins the .NET 10.0.100 SDK through `global.json`.

## Verification checklist

- Parse all XAML files.
- Confirm every menu leaf is command-bound or explicitly disabled.
- Confirm every XAML command identifier is defined and handled.
- Run all unit and UI tests on Windows and Linux.
- Smoke-test active-panel switching before every menu command family.
- Exercise copy/cut/paste, recycle-bin delete, pack/extract, checksums, viewer,
  editor, and multi-rename against temporary files.

## Known limitations

This iteration provides Total Commander-style behavior for capabilities already
supported by RikerCommander plus the new menu selection/navigation/clipboard layer. It
does not claim full Total Commander product parity. FTP, directory sync,
content comparison, archive-as-directory, split/combine, printing, advanced
view modes, and user-configurable command bars remain tracked gaps.
