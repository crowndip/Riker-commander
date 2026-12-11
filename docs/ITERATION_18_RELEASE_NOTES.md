# RikerCommander 0.4.3 — iteration 18 opposite-panel Quick View

Iteration 18 starts from the complete iteration 17 archive. It preserves all
121 main-menu bindings and brings **Quick View (Ctrl+Q)** in line with the core
Total Commander interaction: the selected file is previewed inside the inactive
panel instead of opening the modal F3 viewer.

## Implemented

### Opposite-panel Quick View

- `Ctrl+Q` and **Show → Quick View** toggle one shared Quick View state.
- The inactive file panel is replaced by the preview; the active panel remains
  available for keyboard and mouse selection.
- Changing the active-panel selection reloads the preview automatically.
- Switching active panels moves Quick View to the newly inactive side and previews
  the new active selection.
- Closing Quick View restores the inactive file panel without changing its directory,
  tab or selection state.

### Bounded preview pipeline

- Text preview reads bounded 256 KiB pages through the existing `IFileViewerService`.
- Probable binary files automatically switch to the hexadecimal renderer.
- Previous, next and reload controls are available in the embedded preview.
- Common local image formats are decoded and fitted to the panel when the source is
  no larger than 50 MiB.
- Selection changes cancel superseded work so a slower file cannot overwrite a newer
  preview result.
- Closing or replacing an image preview releases its bitmap resources.
- Unsupported, damaged or inaccessible files report the error inside Quick View
  without blocking panel navigation.

### Integration and tests

- Added `QuickViewViewModel` and `QuickViewPanelView`.
- Added mediator-owned Quick View state and change notification so the menu, shortcut,
  panel layout and close button use the same command path.
- Added regression tests for toggle state, text preview, automatic hexadecimal fallback
  and close behavior.
- Corrected version metadata in both `Directory.Build.props` and the application/macOS
  project properties; all now report **0.4.3**.

## Coverage

| Menu status | Result |
|---|---:|
| Main-menu leaves | 121 |
| Command-bound | 121 |
| Disabled/no-op | 0 |
| Enabled leaves missing commands | 0 |

## Compatibility boundaries

Quick View now follows the opposite-panel workflow for local text, binary and common
image files. It does not yet host Total Commander viewer plugins and does not decode
video, PDF or Office formats. FTP remains an external-client handoff, tree selection
is report-and-index based rather than an embedded expandable tree, and advanced
configuration remains file-based.

## First compilation

The source targets .NET SDK 10.0.100:

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

The packaging environment does not contain a .NET SDK, C# compiler or MSBuild, so
this iteration is statically validated and prepared for first compilation; a
successful compile is not claimed.
