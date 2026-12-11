# RikerCommander 0.4.1 — iteration 16 menu behavior pass

Iteration 16 starts from the complete iteration 15 archive. It preserves the
121/121 main-menu binding coverage and turns several simplified menu operations
into runtime features.

## Implemented

### Working configuration surface

- `button-bar.txt` entries now create visible buttons at startup. Each button
  runs its configured shell command in the active directory with `CAM_DIR` set.
- `hotkeys.txt` entries now create working Avalonia key bindings at startup.
  A configured gesture overrides the same built-in gesture; malformed entries
  are ignored without removing unrelated safety bindings.
- `main-menu.txt` visibility overrides are applied to menu leaves by stable
  command ID at startup.
- `internal-associations.txt` wildcard rules now launch their configured
  executable with the selected file passed as one argument. Unmatched files
  retain the operating-system Open With fallback.

### Display and comparison

- Thumbnail mode now decodes local image files on demand instead of only
  enlarging file-type icons.
- Image previews are limited to source files no larger than 50 MiB, failures
  fall back to normal icons, and loaded previews are released when another
  view mode is selected.
- **Compare contents (internally)** now performs a separate BOM-aware line
  comparison, bounded to 100,000 lines and 200 displayed differences.
- The existing SHA-256 and first-byte-offset comparison remains available from
  the standard compare command.

### Persistence

- **Save position** and **Save settings** output is now consumed at the next
  application start after both file panels are registered.
- Existing saved directories are restored independently; invalid or missing
  directories do not prevent the other panel from restoring.
- Saved panel modes and the FTP hidden-file preference are restored when
  present.

## Coverage

| Menu status | Result |
|---|---:|
| Main-menu leaves | 121 |
| Command-bound | 121 |
| Disabled/no-op | 0 |
| Enabled leaves missing commands | 0 |

## Compatibility boundaries

This source does not claim binary identity with proprietary Total Commander
subsystems. FTP remains an external-client handoff, tree view remains a report,
only local image formats receive decoded thumbnails, and advanced configuration
is file-based rather than a drag-and-drop designer.

## Validation target

The source targets .NET SDK 10.0.100:

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

The packaging environment does not contain a .NET SDK, so this iteration is
statically validated and prepared for first compilation; a successful compile
is not claimed.
