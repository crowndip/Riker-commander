# Riker Commander iteration 36 release notes

Version: **0.6.6**  
Date: **2026-12-08**

## Scope

Iteration 36 advances the Total Commander Net-menu workflow from prompt-only FTP profiles and list-only transfer to a visual connection manager and managed FTP/explicit-FTPS remote browser.

## Visual connection manager

- **Net → FTP New Connection** opens an editable profile grid instead of a text prompt.
- Profiles can be created, edited, duplicated and deleted.
- A connection chooser is also used by **Net → FTP Connect**.
- Names must be unique; URLs must be credential-free `ftp://`, `ftps://`, or `sftp://` values.
- The backward-compatible `name|URI|user` format is written atomically.
- User names may be retained; passwords are never written to profile or state files.

## Managed FTP/FTPS remote browser

- Authenticated FTP and explicit-FTPS sessions open a managed remote directory browser.
- Common Unix and Windows FTP directory-listing formats are supported.
- The browser shows name, type, size and modified time and supports refresh, parent and child-directory navigation.
- Navigation is contained below the profile's configured root and rejects unsafe remote names.
- Hidden dot-prefixed entries can be shown or hidden, and the preference is persisted without secrets.
- A selected remote file downloads transactionally into the active local panel directory.
- Existing local files are preserved through collision-safe destination naming.
- SFTP continues to use the registered platform client; a native SFTP provider remains partial.

## Security and failure behavior

- Credentials remain only in the active process and are passed only to the connected authority.
- Child names are escaped as a single URI path segment; names containing path separators are rejected.
- Downloads use unique temporary files and commit only after success.
- Cancellation aborts the underlying FTP request; listing and transfer requests have bounded timeouts.
- Unsupported proprietary directory-listing rows are ignored rather than guessed.

## Regression coverage

Added tests for:

- visual-editor profile validation and password-free serialization;
- Unix-style and Windows-style FTP directory listings;
- safe child-URI escaping and path-traversal rejection.

## Feature tracking

| Status | Iteration 35 | Iteration 36 |
|---|---:|---:|
| Implemented screenshot actions | 78 | **79** |
| Partial screenshot actions | 5 | **4** |
| Missing screenshot actions | 0 | **0** |
| Main-menu command-bound leaves | 138/138 | **138/138** |

**FTP New Connection** is now classified as implemented. The remaining four partial screenshot actions are FTP Connect, FTP Disconnect, FTP Show Hidden Files and obsolete physical PORT-cable transport. FTP remains partial because the remote browser is modal rather than a full two-panel provider and SFTP still uses the platform client.

## First compilation

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Target: .NET SDK 10.0.100 / `net10.0`.
