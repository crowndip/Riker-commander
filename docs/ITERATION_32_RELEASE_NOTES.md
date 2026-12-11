# Riker Commander iteration 32 release notes

Version: **0.6.2**  
Date: **2026-12-08**

## Scope

Iteration 32 completes the provider path for **Show → Quick View Panel** while preserving the existing opposite-panel workflow. Quick View can now use ordered, user-configured external providers and includes safe built-in text extraction for modern Microsoft Office and OpenDocument packages.

## Quick View providers

- Added ordered `viewer` entries to the existing plugin registry:
  - `viewer|name|masks|absolute executable path`
  - masks support `*`, `?`, and semicolon-separated alternatives;
  - the first matching enabled provider is used.
- Starts the configured executable directly, never through a command shell.
- Passes the selected file path as exactly one argument.
- Accepts bounded UTF-8 standard output as the preview body.
- Enforces a 15-second execution limit, a 1 MiB output limit, and a 64 KiB diagnostic limit.
- Cancels and terminates stale provider processes when selection changes or Quick View closes.
- Rejects relative executable paths and ignores malformed/disabled registry rows.
- Surfaces missing providers, non-zero exits, timeouts, empty output, and launch failures inside Quick View rather than blocking panel navigation.

The **Configuration → Plugins** command creates/opens the registry with the new contract and an example. Existing non-viewer registry kinds remain reserved.

## Built-in document preview

- Added bounded, read-only text extraction for DOCX/DOCM/DOTX/DOTM, XLSX/XLSM/XLTX/XLTM, PPTX/PPTM/POTX/POTM, ODT, ODS, and ODP.
- Reads package entries in memory without extracting them to disk.
- Prohibits DTD processing and external XML resolution.
- Limits source archives to 100 MiB, individual XML parts to 8 MiB, and preview text to 1 MiB.
- Preserves the existing image, paged text, automatic hexadecimal, cancellation, and resource-disposal paths.

PDF, video, legacy binary Office, and organization-specific formats can be handled by configured providers. Native Total Commander WLX binary loading is intentionally not used because Riker Commander is cross-platform; the executable provider contract is the portable equivalent.

## Regression coverage

Five tests cover:

- ordered viewer-provider parsing and invalid-row rejection;
- Total Commander-style `*`/`?` wildcard matching;
- one-argument, no-shell process construction;
- in-memory DOCX text extraction;
- oversized package-entry rejection.

## Feature tracking

| Status | Iteration 31 | Iteration 32 |
|---|---:|---:|
| Implemented screenshot actions | 74 | **75** |
| Partial screenshot actions | 9 | **8** |
| Missing screenshot actions | 0 | **0** |
| Main-menu command-bound leaves | 138/138 | **138/138** |

The remaining eight partial screenshot actions are the managed FTP/FTPS/SFTP panel family, authenticated list download, legacy physical PORT transport, provider-defined custom columns, and richer thumbnail generation/caching.

## First compilation

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
```

Target: .NET SDK 10.0.100 / `net10.0`.
