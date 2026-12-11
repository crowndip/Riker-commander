# RikerCommander 0.4.0 — iteration 15 menu completion

Iteration 15 starts from the complete iteration 14 archive and connects every
visible main-menu leaf to an executable command. The menu-binding audit now
reports 121 command-bound leaves and no disabled/no-op leaves.

## Added

### Panel display modes

- Brief mode (`Ctrl+F1`) with name-focused columns.
- Full mode (`Ctrl+F2`) with extension, size and date details.
- Comments mode (`Ctrl+Shift+F2`) backed by Total Commander-compatible
  `descript.ion` metadata.
- Directory-tree report (`Ctrl+F8`).
- Large-row thumbnail/icon mode (`Ctrl+Shift+F1`).
- Persisted custom-column definitions and named custom view modes.

### FTP handoff state

- Tracks the currently handed-off FTP/FTPS/SFTP URI without storing credentials.
- Disconnect clears RikerCommander's handoff state.
- Remote hidden-file preference is persisted with the handoff state.
- External protocol clients remain responsible for their own connection process,
  credentials and hidden-file behavior.

### Configuration commands

- Editors for button-bar, main-menu visibility, hotkey, internal-association and
  plugin registry files under the platform RikerCommander configuration directory.
- Direct opening of the settings-file directory.
- Atomic saving of panel positions and session state.

### UI and model integration

- Added `PanelViewMode` and active-panel view-mode dispatch.
- Added comment metadata to file-system node view models.
- Added dynamic detail/comment column visibility and row density to the panel.
- Added Total Commander-style keyboard bindings for all new display modes.

## Coverage

| Menu | Leaves | Command-bound | Disabled |
|---|---:|---:|---:|
| Files | 48 | 48 | 0 |
| Mark | 11 | 11 | 0 |
| Commands | 15 | 15 | 0 |
| Net | 10 | 10 | 0 |
| Show | 18 | 18 | 0 |
| Configuration | 11 | 11 | 0 |
| Start | 3 | 3 | 0 |
| Help | 5 | 5 | 0 |
| **Total** | **121** | **121** | **0** |

## Compatibility boundary

Every menu item now executes a defined operation, but this release does not claim
binary or behavioral identity with proprietary Total Commander subsystems.
Specifically, FTP remains an external-client handoff, tree view is a generated
report rather than an embedded tree renderer, thumbnail mode currently enlarges
icon rows rather than decoding content previews, and text registry editors do not
yet provide drag-and-drop visual designers.

## Validation target

The source is prepared for .NET SDK 10.0.100. Run:

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```
