# Riker Commander iteration 38 release notes

Version: **0.6.8**  
Date: **2026-12-08**

## Scope

Iteration 38 completes the two remaining FTP placement and live-menu gaps visible in the supplied Total Commander Net-menu reference. The authenticated FTP/explicit-FTPS/SFTP browser is now hosted in a primary file-panel position rather than a modal window.

## Primary remote panel

- **Net → FTP Connect** replaces the currently active local panel in place with the authenticated remote session.
- The opposite local panel remains available and is used as the collision-safe download target.
- The remote panel provides parent/child navigation, refresh, file type/size/time metadata, F5 download, target-path feedback and explicit disconnect.
- Clicking the remote panel activates its underlying panel position, so panel switching remains consistent with the twin-panel model.
- FTP and FTPS credentials remain in memory only. SFTP continues to require a pinned `SHA256:base64` host key.
- Disconnect disposes the live provider, cancels current work and reveals the preserved local panel state.

## Live hidden-file behavior

- **Net → FTP Show Hidden Files** immediately re-filters the open remote panel.
- The panel's own hidden-files button updates the same session state.
- The preference remains available to the next FTP/FTPS/SFTP session without persisting a password.

## Regression coverage

Added tests for:

- live dot-file projection with hidden files enabled and disabled;
- placing a remote provider over a registered file panel;
- raising remote-panel layout notifications;
- disposing and removing the remote provider on close.

## Feature tracking

| Status | Iteration 37 | Iteration 38 |
|---|---:|---:|
| Implemented screenshot actions | 80 | **82** |
| Partial screenshot actions | 3 | **1** |
| Missing screenshot actions | 0 | **0** |
| Main-menu command-bound leaves | 138/138 | **138/138** |

**FTP Connect** and **FTP Show Hidden Files** are now classified as implemented. The only remaining screenshot-level partial is **PORT Connection To Other PC**, where Riker Commander intentionally provides a current authenticated network-path workflow instead of emulating obsolete serial/parallel cable hardware.

Product-level FTP enhancements such as upload, remote rename/delete, recursive/resumed background transfers, certificate-policy UI and public-key SFTP authentication remain tracked separately and are not hidden by the screenshot-parity classification.

## First compilation

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Target: .NET SDK 10.0.100 / `net10.0`.
