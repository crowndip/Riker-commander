# Riker Commander iteration 35 release notes

Version: **0.6.5**  
Date: **2026-12-08**

## Scope

Iteration 35 upgrades **Net → FTP Download From List** from anonymous-only FTP/FTPS transport to a session-authenticated workflow while preserving the existing safe, transactional destination behavior.

## FTP/FTPS session credentials

- Profiles use `name|URI|user`; the user-name field is optional and legacy `name|URI` rows remain valid.
- Embedded URI credentials are rejected so a password cannot be copied accidentally into a profile or report.
- FTP/explicit-FTPS connect opens a dedicated password-masked credential dialog and verifies access with a bounded directory-list request.
- Passwords are retained only in the active process. Profile and state files contain no password.
- Disconnect clears the active URI and in-memory credential and writes only non-secret state.
- SFTP keeps the existing platform-client handoff; a managed remote panel is still tracked as partial.

## Authenticated list downloads

- Relative entries resolve against the active FTP/FTPS profile.
- Session credentials are reused only when the candidate URI has the same scheme, IDN host, and effective port as the active session.
- Absolute entries for another authority never receive the active credential.
- HTTP/HTTPS entries remain supported without FTP credential forwarding.
- Each item downloads to a unique temporary file, commits only after success, preserves existing destinations through unique naming, and records its result in the report.

## Regression coverage

Tests cover:

- legacy and user-name profile parsing plus serialization round trips;
- embedded URI credential rejection;
- same-authority matching across host case and default ports;
- scheme, host, and port isolation for session credentials.

## Feature tracking

| Status | Iteration 34 | Iteration 35 |
|---|---:|---:|
| Implemented screenshot actions | 77 | **78** |
| Partial screenshot actions | 6 | **5** |
| Missing screenshot actions | 0 | **0** |
| Main-menu command-bound leaves | 138/138 | **138/138** |

The five remaining partial screenshot actions are the FTP/SFTP remote-panel family and obsolete physical PORT-cable transport. FTP Download From List is now classified as implemented for HTTP, HTTPS, FTP and explicit FTPS.

## First compilation

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Target: .NET SDK 10.0.100 / `net10.0`.