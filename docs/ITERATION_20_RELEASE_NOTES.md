# RikerCommander 0.5.0 — iteration 20 remaining-menu pass

Iteration 20 starts from the complete Riker Commander V19 source archive and implements every menu action that the screenshot tracker previously classified as missing. The project preserves its cross-platform architecture; where modern operating systems cannot reproduce a legacy Total Commander transport exactly, the replacement and its boundary are stated explicitly.

## Implemented

### Commands

- **Search in separate Process** starts a second RikerCommander process in the active directory with its search panel enabled.
- New command-line options `--new-instance`, `--path`, and `--search` support that workflow.
- Normal launches still use the existing single-instance mutex; only the explicit menu workflow bypasses it.

### Mark and Show filtering

- **Mark Newer, Hide Same Files** now marks newer/missing/type-or-size-different active-panel entries and hides matching or older entries.
- **Only Selected Files** snapshots the active selection into a path-based panel filter.
- **All Files** and directory changes clear the temporary filter.
- File-watcher updates respect the filter while it is active.

### Net

- **Show Admin Shares** runs Windows `net share` and opens the complete local-share report. On non-Windows platforms it reports the platform boundary without invoking a shell command.
- **FTP Download From List** reads a line-oriented list, accepts absolute HTTP/HTTPS/FTP/FTPS URIs or paths relative to the active FTP profile, downloads through sibling temporary files, avoids overwriting existing names, refreshes the active panel, and reports each success/failure.
- **PORT Connection To Other PC** provides the supported modern equivalent by navigating to a reachable UNC/network path or handing an SMB/file URI to the platform. Legacy serial/parallel cable protocols are not claimed.

### Show and layout

- **Separate Tree** toggles a persistent active-panel child-directory navigator and is bound to `Ctrl+Shift+F8`.
- **Vertical Arrangement** switches the existing live panel hosts and splitter between side-by-side and stacked layouts without recreating the panel view models.

## Tracking

- Main-menu coverage: **135/135 command-bound leaves**, 0 disabled/no-op leaves.
- Screenshot tracker: **83/83 rows classified**, with **52 Implemented**, **31 Partial**, and **0 Missing**.
- Product-level partials remain for managed authenticated FTP/SFTP panels, a recursively lazy tree hierarchy, obsolete physical PORT transport, richer archive/encoding/checksum format support, and dedicated dialogs where RikerCommander currently uses bounded reports.
- Active build/publish workflows, package paths, shell scripts, README, and install instructions are aligned to the actual `net10.0` target.

## First compilation

The complete source targets .NET SDK 10.0.100:

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

The packaging environment has no .NET SDK, C# compiler, or MSBuild, and the SDK endpoint returned HTTP 403. Therefore this package is statically validated and ready for its first compilation, but a successful compilation is not claimed.
