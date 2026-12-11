# Riker Commander / RikerCommander iteration 6

This delivery is the complete cumulative source tree, not a patch. It contains
the solution, all production and test projects, Avalonia resources, assets,
packaging scripts, workflows, documentation, the Iteration 5 multi-rename UI,
and the Iteration 6 changes below.

## User-facing feature: checksums and manifests

1. Select one or more files in either panel.
2. Press **Ctrl+Shift+C** on Windows/Linux or **Meta+Shift+C** on macOS. The
   command is also available as **Checksums** in the file context menu.
3. Choose SHA-256 or SHA-512.
4. Calculate hashes, create a GNU-style manifest in the current directory, or
   verify an existing `.sha256`/`.sha512` manifest.

The results grid reports verified, mismatched, missing, and security-rejected
entries. Long-running calculations can be cancelled. Manifest creation is
atomic and refuses to overwrite an existing manifest; choose another name when
one already exists.

Security rules for manifests:

- Absolute paths and `.`/`..` traversal are rejected.
- Duplicate destinations are rejected.
- Entries are confined to the manifest directory.
- Symbolic-link/reparse-point traversal is rejected.
- Malformed lines and unsupported hash lengths are rejected.
- SHA-256 and SHA-512 are selected from the checksum length when verifying.

## Archive extraction hardening

Archive extraction no longer delegates unrestricted writes to a bulk helper.
RikerCommander now:

- validates every normalized output path against the extraction root;
- rejects absolute paths, traversal, archive links, and existing link/reparse
  points below the extraction root;
- enforces a 10,000-entry default limit;
- enforces a 2 GiB per-entry and 10 GiB total uncompressed-byte default limit;
- checks actual emitted bytes as well as archive metadata;
- refuses to overwrite existing files or directories;
- writes each file to a unique sibling temporary file before committing it;
- supports operation cancellation during extraction;
- removes temporary files and rolls back newly created output after a failed or
  cancelled extraction, without deleting pre-existing content.

Single-file XZ/LZip/BZip2 extraction now uses the same cancellation, quota,
staging, and cleanup principles.

## Automated regression coverage added

Checksum tests cover:

- known SHA-256 and SHA-512 values;
- multi-file manifest creation and verification;
- file names containing spaces;
- duplicate input deduplication;
- changed and missing files;
- traversal and duplicate manifest entries;
- cancellation and temporary-file cleanup.

Archive tests cover:

- ZIP path traversal;
- preservation of an existing destination;
- entry-count and actual-byte limits;
- rollback of files created before a later entry fails;
- temporary-file cleanup;
- pre-cancelled extraction.

## Build, test, and run

### Prerequisites

- .NET 10 SDK.
- Linux desktop packages required by Avalonia for your distribution.

From the repository root:

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --no-restore --configuration Release
dotnet test RikerCommander.sln --no-build --configuration Release
dotnet run --project src/RikerCommander/RikerCommander.csproj --framework net10.0
```

Compatibility publish targeting .NET 8:

```bash
dotnet publish src/RikerCommander/RikerCommander.csproj \
  --configuration Release \
  --framework net8.0 \
  --self-contained false
```

Platform packaging helpers are under `scripts/`; installation details are in
`docs/INSTALL.md`.

## Verification status in this delivery environment

The complete source tree was checked for project/resource/Avalonia XML validity,
patch/conflict artifacts, feature wiring, and archive packaging integrity.
The environment does not contain a .NET SDK, and the official SDK binary
endpoints returned HTTP 403. Compilation and tests therefore could not be run in
this container. The new code and tests are marked **implemented, not
platform-verified**. Run the commands above on Windows and Linux before using
these changes with irreplaceable data.

## Next priorities

1. Compile and run the complete solution and test suite on Windows and Linux.
2. Add byte-level progress to file copy, archive extraction, and checksums.
3. Add hostile hard-link, sparse-file, encrypted, malformed, and race fixtures.
4. Add copied-file verification and an operation journal/crash recovery.
5. Add multi-rename presets, per-row inclusion, and undo journaling.
