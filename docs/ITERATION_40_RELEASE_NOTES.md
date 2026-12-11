# Riker Commander iteration 40 release notes

Version: **0.7.0**  
Date: **2026-12-08**

## Scope

Iteration 40 extends the managed remote panel behind **Net → FTP Connect** and **Net → PORT Connection To Other PC** from download-only UI to provider-neutral two-way file management. The five supplied Total Commander 10.50 menu screenshots remain fully implemented; this pass addresses a product-level behavior gap recorded after iteration 39.

## Remote panel commands

- **F5 Download** continues to copy the selected remote file transactionally to the opposite local panel.
- **Shift+F5 Upload** copies the selected/current file from the opposite local panel into the current remote directory.
- **F6 Rename** prompts for one safe remote name and refuses an existing target.
- **F7 New folder** creates one directory in the current remote location.
- **Delete** removes the selected remote file or empty directory only after the user types its exact name.
- Matching visible controls are provided for pointer-driven use.

## Transport integration

- The provider-neutral mutation API supports FTP, explicit FTPS, SFTP and authenticated PORT peers.
- FTP/FTPS uses command-specific managed requests without shell interpolation.
- SFTP uses the existing session password and mandatory pinned SHA-256 host key.
- PORT reuses the sandboxed upload/create/rename/delete protocol primitives introduced in iteration 39.
- Credentials and PORT access codes remain in memory only.

## Safety

- Remote names are restricted to one safe path segment; separators, NUL, CR/LF, `.` and `..` are rejected.
- Uploads never deliberately overwrite a listed remote entry. Existing names allocate `name (n).ext`.
- Rename and create-directory reject existing names before dispatch.
- Delete requires exact case-sensitive name confirmation.
- PORT uploads retain transactional temporary-file commit and root-containment protections.
- FTP/FTPS server behavior is not assumed to be transactional; recursive and resumable transfer remains future work.

## Regression coverage

Added tests for:

- safe remote-name normalization;
- case-insensitive collision detection;
- deterministic collision-free upload naming;
- provider-neutral upload, rename, create-directory and delete through an authenticated loopback PORT server.

## Feature tracking

| Status | Iteration 39 | Iteration 40 |
|---|---:|---:|
| Implemented screenshot actions | 83 | **83** |
| Partial screenshot actions | 0 | **0** |
| Missing screenshot actions | 0 | **0** |
| Main-menu command-bound leaves | 138/138 | **138/138** |

## Remaining product-level work

- Recursive remote upload/download and directory synchronization.
- Transfer resume and background-queue integration.
- FTP/FTPS certificate policy UI and richer overwrite choices.
- SFTP public-key authentication.
- Windows/Linux/macOS end-to-end testing against reachable FTP, FTPS and SFTP servers.

## First compilation

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Target: .NET SDK 10.0.100 / `net10.0`.
