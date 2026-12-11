# Riker Commander / RikerCommander iteration 8

This archive is the complete cumulative source project, not a patch. It contains
the full 33-project solution, the original empty `RikerCommander.Factories` project
placeholder (removed in iteration 30 because it contained no source and was not part
of the solution), Avalonia UI and resources, packaging scripts, workflows, prior
iteration notes, and the changes below.

## Version

Iteration 8 updates the application and bundle version to **0.3.3**.
An included `global.json` selects .NET SDK 10.0.100 with roll-forward to newer
.NET 10 feature bands, making the required toolchain explicit after extraction.

## Reliability and safety fixes

### Archive cancellation no longer leaves operations hanging

Archive pack and extract operations now set a terminal `Cancelled` state before
propagating cancellation. Unexpected processor failures set `Failed`. Previously,
a cancellation exception could leave an internal archive operation in
`InProgress`, preventing its composite operation from completing.

### Transactional archive creation

Archive creation no longer opens or truncates the destination directly. It now:

1. preflights and deduplicates every input file;
2. validates that every input is inside the selected source root;
3. rejects symbolic-link/reparse-point sources until an explicit link policy is
   implemented;
4. excludes the destination archive when it is inside a selected source tree;
5. writes to a unique sibling `.rikercommander-pack-*.tmp` staging file;
6. finalizes and closes the archive;
7. replaces the destination only after successful completion; and
8. removes the staging file after cancellation or failure.

An existing destination therefore remains intact if archive creation is cancelled
or fails before commit.

### Archive entry collision checks

Preflight rejects duplicate archive entry paths using a case-insensitive comparer.
This prevents creation of archives that cannot be extracted safely on Windows or
other case-insensitive filesystems.

## Feature update: archive progress

Archive pack and extract interfaces now accept progress callbacks. Pack operations
report completed-entry progress and reserve the final one percent for finalization
and atomic commit. Extraction reports monotonic compressed-input progress while
entries are streamed and reserves completion for the final staged-file commit.
The existing operations UI receives these updates automatically.

Single-file XZ/LZip/BZip2 extraction uses the same progress contract.

## Regression coverage added

- cancellation during archive creation preserves an existing destination;
- cancelled archive creation removes its staging file;
- archive creation progress is monotonic and reaches completion;
- extraction progress is monotonic and reaches completion;
- archive creation rejects source files outside the chosen root;
- pre-cancelled pack and extract operations enter `Cancelled`; and
- pre-cancelled operations do not invoke archive processors.

## Build, test, and run

### Prerequisites

- .NET 10 SDK;
- Linux desktop libraries required by Avalonia for your distribution.

From the extracted project root:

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

The archive and source tree were statically validated for project/resource/Avalonia
XML structure, workflow YAML, changed C# delimiters, interface call sites, stale
pause references, conflict markers, and temporary build artifacts. ZIP integrity
was also checked.

The container does not include a .NET SDK, and the official SDK endpoints return
HTTP 403. Compilation, automated test execution, and Windows/Linux runtime
verification therefore remain pending. Run the commands above before using the
application on irreplaceable data.

## Next priorities

1. Compile and execute the full solution and all tests on Windows and Linux.
2. Add a durable operation journal, staged-file discovery, and crash recovery.
3. Define a consistent symbolic-link/junction policy for recursive operations.
4. Add copied-file verification and multi-rename undo journaling.
5. Begin the read-only internal text/hex viewer after the stability baseline passes.
