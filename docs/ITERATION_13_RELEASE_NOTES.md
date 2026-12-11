# RikerCommander 0.3.8 — iteration 13 menu implementation

## Summary

Iteration 13 continues from the saved Iteration 12 source and raises main-menu coverage from 61 to 91 of 121 actionable leaves. It implements 30 additional Total Commander-style menu actions with integrated active-panel routing and a reusable value prompt. Unsupported platform and layout features remain explicitly disabled rather than acting as no-ops.

## Added in this iteration

- Attribute editing for selected files and directories (R/H/S/A/normal).
- Windows/application association routing through the existing Open With flow.
- Internal binary content comparison with size, SHA-256 and first-difference offset.
- ZIP archive integrity testing by opening and reading every entry.
- Archive configuration routing to application settings.
- Split to numbered `.001` parts and combine numbered parts.
- MIME/Base64 encoding and decoding.
- Printable directory listings, including recursive listings, and file-open printing flow.
- Network-path and column copy variants.
- Copy-in-current-panel with collision-safe generated names.
- Wildcard group select/unselect (`*`, `?`, and semicolon-separated masks).
- Directory comparison and newer/different marking against the opposite panel.
- Directory-tree, system-information, and volume-information reports.
- Total Commander-compatible `descript.ion` comment editing.
- Network-neighborhood opening and default-mail-client handoff with selected path list.
- Quick View and executable/program filtering.
- New shortcuts: Shift+F5, Ctrl+F9, Ctrl+F11, and Alt+F10.
- Reusable `TextInputDialog` for masks and numeric menu options.

## Coverage

| Status | Count |
|---|---:|
| Actionable menu leaves | 121 |
| Enabled and command-bound | 91 |
| Explicitly disabled | 30 |
| Enabled leaves without commands | 0 |

## Remaining roadmap

The 30 disabled leaves require larger product subsystems or platform-specific UI: bidirectional synchronization, self-extracting archives, persistent FTP/SFTP sessions, network-drive and share administration, alternate list/tree/thumbnail/custom-column renderers, unsorted enumeration, configurable button/menu/hotkey/plugin registries, and a user-defined Start menu.

## Verification

Run from the repository root:

```bash
python3 scripts/verify_menu_bindings.py
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

The repository pins .NET SDK 10.0.100 in `global.json`.
