# Riker Commander iteration 37 release notes

Version: **0.6.7**  
Date: **2026-12-08**

## Scope

Iteration 37 advances the Total Commander Net-menu workflow by replacing the
external SFTP-client handoff with a managed, host-key-verified SFTP session.

## Managed SFTP

- **Net → FTP Connect** now opens SFTP profiles in the integrated remote browser.
- Password-authenticated SFTP supports directory listing, parent/child navigation,
  file metadata, hidden-file filtering and transactional selected-file downloads.
- **FTP Download From List** accepts relative and absolute same-authority SFTP
  entries and preserves exact-origin credential isolation.
- **FTP Disconnect** clears FTP, FTPS and SFTP credentials and managed state; no
  external SFTP client remains running.

## Host-key security

- SFTP profiles persist a non-secret pinned `SHA256:base64` host-key fingerprint.
- A connection fails closed when the fingerprint is absent, malformed or does not
  match the server key.
- User names and host-key fingerprints may be stored; passwords remain in memory
  only and are never written to profile, state or report files.
- Remote URI path segments are decoded individually and reject traversal, encoded
  separators and NUL characters.

## Regression coverage

Added tests for:

- SFTP profile round trips without password persistence;
- strict SHA-256 host-key fingerprint validation;
- safe SFTP path decoding and traversal rejection.

## Feature tracking

| Status | Iteration 36 | Iteration 37 |
|---|---:|---:|
| Implemented screenshot actions | 79 | **80** |
| Partial screenshot actions | 4 | **3** |
| Missing screenshot actions | 0 | **0** |
| Main-menu command-bound leaves | 138/138 | **138/138** |

**FTP Disconnect** is now classified as implemented. The three remaining partial
screenshot actions are FTP Connect (the browser is modal rather than a primary
panel), FTP Show Hidden Files (the main menu cannot alter an open modal browser),
and obsolete physical PORT-cable transport.

## First compilation

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Target: .NET SDK 10.0.100 / `net10.0`.