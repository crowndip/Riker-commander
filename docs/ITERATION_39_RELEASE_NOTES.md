# Riker Commander iteration 39 release notes

Version: **0.6.9**  
Date: **2026-12-08**

## Scope

Iteration 39 completes the last partial action in the five supplied Total Commander 10.50 menu screenshots. **Net → PORT Connection To Other PC** now provides the same two-computer Server/Client workflow through a portable direct-peer transport suitable for current operating systems.

## Direct-peer server and client

- A dedicated dialog exposes separate **Server** and **Client** tabs.
- The server shares exactly one selected directory and generates a session-only one-time access code.
- The client enters the server computer name/IP, TCP port and access code, verifies the connection, and opens the peer in the active primary file-panel position.
- The historical physical parallel cable is replaced by an authenticated `RIKER-PORT/1` TCP protocol. Remote program execution is not provided.
- Reopening the dialog shows whether a server is active and provides an explicit stop action.

## Remote operations and panel integration

- The connected peer supports directory listing, type/size/time metadata, parent/child navigation, refresh, live hidden-file filtering, staged collision-safe F5 download to the opposite local panel and explicit disconnect.
- The protocol also exposes tested upload, create-directory, rename and delete primitives for provider expansion.
- Uploads are written to unique temporary files and committed only after the declared byte count is received.
- Existing files and directories are never silently overwritten.

## Security and containment

- Access codes are generated cryptographically, compared in fixed time and never persisted.
- Every remote path is resolved beneath the selected share root.
- Absolute paths, `.`/`..`, encoded separators, NUL characters, symbolic links and reparse points are rejected.
- The shared root cannot be deleted.
- Framed control messages, directory entry counts and operation duration are bounded.
- Process arguments and shells are not involved in the peer protocol.
- The peer stream is authenticated but not encrypted; the dialog explicitly limits it to a trusted local network. TLS with peer-fingerprint pinning remains a product-level hardening item for untrusted networks.

## Regression coverage

Added tests for:

- access-code and peer-URI validation;
- authenticated loopback listing and download;
- transactional upload, rename, directory creation and deletion;
- wrong-access-code rejection;
- traversal and encoded-separator rejection.

## Feature tracking

| Status | Iteration 38 | Iteration 39 |
|---|---:|---:|
| Implemented screenshot actions | 82 | **83** |
| Partial screenshot actions | 1 | **0** |
| Missing screenshot actions | 0 | **0** |
| Main-menu command-bound leaves | 138/138 | **138/138** |

The five supplied menu screenshots now have no actions classified Partial or Missing. Product-level enhancements—especially full remote mutation UI, recursive/resumable background transfers and platform end-to-end testing—remain tracked separately and are not hidden by the screenshot-parity result.

## First compilation

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Target: .NET SDK 10.0.100 / `net10.0`.
