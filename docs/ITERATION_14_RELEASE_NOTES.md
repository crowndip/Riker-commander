# RikerCommander 0.3.9 — iteration 14 menu implementation

Iteration 14 continues from the complete iteration 13 source and enables 13
additional menu leaves. The main menu now has 104 command-bound leaves and 17
explicitly disabled leaves; no enabled leaf is a no-op.

## Implemented

### Directory synchronization

- Recursive scan of both active panel roots.
- Preview, left-to-right, right-to-left and newer-wins modes.
- Missing-file and changed-file planning with a two-second timestamp tolerance.
- Transactional file replacement through a same-volume temporary file.
- Conflict reporting when a newer-wins decision is unsafe.
- Conservative no-deletion policy.
- Both panels refresh after execution.

This is intentionally not described as complete Total Commander synchronization
parity. A dedicated preview grid, filters, cancellation/progress, resumability
and explicit delete propagation remain tracked.

### Self-extracting archives

- Opens ZIP-compatible self-extracting archives into a unique temporary working
  directory and navigates the active panel there.
- Rejects path traversal outside the temporary root.
- Treats the original archive as read-only; changes in the temporary directory
  do not rewrite it.

### Network and FTP integration

- Saves credential-free named ftp/ftps/sftp profiles under RikerCommander's per-user
  configuration directory.
- Routes Ctrl/Meta+F to FTP connection (file search remains Alt+F7) and
  Ctrl+PageDown to ZIP-compatible self-extracting archive opening.
- Validates protocol and host and rejects embedded credentials before handing a
  URI to the platform protocol handler.
- Adds Windows network-drive mapping/unmapping through `net use`.
- Adds Windows directory share/unshare administration through `net share`.
- Captures exit codes, standard output and errors in operation reports.

A managed FTP provider, credential vault, remote hidden-file toggle and managed
disconnect are still disabled and tracked.

### Start menu and native order

- Persistent `name|command` user-command registry.
- Edit/change commands open the registry in the configured editor.
- Named commands execute in the active panel directory with `CAM_DIR` exported.
- New `SortingMode.None` preserves provider enumeration order; watcher-created
  entries append without a sort pass.

## Tracking

`docs/MENU_FEATURE_TRACKER.md` is the menu source of truth:

| Status | Count |
|---|---:|
| Actionable menu leaves | 121 |
| Enabled and command-bound | 104 |
| Explicitly disabled | 17 |
| Enabled leaves missing commands | 0 |

## Version

Application, package and macOS bundle versions are **0.3.9**.

## Validation expectations

The repository includes a static menu-binding audit. A first build requires the
.NET SDK selected by `global.json` (10.0.100):

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```
