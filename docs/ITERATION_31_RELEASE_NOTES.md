# Riker Commander iteration 31 release notes

Version: **0.6.1**  
Date: **2026-12-08**

## Scope

Iteration 31 replaces the **Net → Network Connections…** operating-system folder handoff with an integrated cross-platform connection manager. The implementation preserves the rebranded V30 source baseline and advances the supplied Total Commander screenshot tracker by one complete action.

## Integrated Network Connections manager

- Lists active Windows mapped resources by parsing `net use` without relying on shell text interpolation.
- Lists Linux SMB/CIFS, NFS, SSHFS, WebDAV and related network mounts from `/proc/self/mounts`, including escaped mount paths.
- Lists macOS SMB/AFP/NFS network volumes from the native mount inventory.
- Creates network connections through:
  - Windows `net use`, with optional drive letter and persistent/non-persistent mapping;
  - Linux GIO mounting for supported network URIs;
  - the native macOS network-volume workflow.
- Disconnects the selected mapping or mount using the platform-native command.
- Refreshes the inventory and opens the selected mounted location.
- Submits every native command through `ProcessStartInfo.ArgumentList`; no command shell is involved.
- Rejects credentials embedded in network URIs. Authentication is requested and retained by the operating system rather than written to Riker Commander configuration.

## Regression coverage

Six tests cover:

- Windows mapped and unlettered connection parsing;
- Linux network-mount filtering and escaped mount paths;
- macOS network-volume parsing;
- GIO network-mount inventory parsing;
- argument-isolated Windows connect/disconnect planning;
- Linux GIO connect/disconnect planning and embedded-credential rejection.

## Feature tracking

| Status | Iteration 30 | Iteration 31 |
|---|---:|---:|
| Implemented screenshot actions | 73 | **74** |
| Partial screenshot actions | 10 | **9** |
| Missing screenshot actions | 0 | **0** |
| Main-menu command-bound leaves | 138/138 | **138/138** |

The remaining nine partial screenshot actions are the managed FTP/FTPS/SFTP panel family, authenticated list download, legacy physical PORT transport, provider/plugin-defined columns, richer thumbnails and additional Quick View providers.

## First compilation

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Target: .NET SDK 10.0.100 / `net10.0`.
