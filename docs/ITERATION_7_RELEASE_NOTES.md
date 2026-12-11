# Riker Commander / RikerCommander iteration 7

This archive is the complete cumulative source project, not a patch. It contains
the full solution, all production and test projects, Avalonia UI and resources,
packaging scripts, workflows, Iterations 5 and 6, and the changes below.

## Version

Iteration 7 updates the application and bundle version to **0.3.2**.

## User-facing updates

### Live copy progress

Transactional local file copies now read and write in bounded pooled chunks and
publish byte-level progress to the existing operations UI. Progress reaches 100%
only after metadata has been copied and the staged file has been committed to its
destination.

Multi-stage operation progress is now weighted by the actual number of internal
operations. Empty stages no longer distort progress, and move operations retain
the completed copy-stage contribution while their delete stage runs.

### Checksum progress

SHA-256/SHA-512 calculation, checksum-manifest creation, and manifest verification
now publish current-file, file-count, and byte progress. The checksum dialog shows
a live progress bar and the name of the file currently being processed. Existing
cancellation remains available.

## Reliability fixes

- Removed the public pause/unpause contract and pause states that previously led
  to `NotImplementedException`. RikerCommander did not expose a pause button and did not
  actually pause active I/O. A future pause implementation must be cooperative
  across every long-running provider before the capability is advertised again.
- Cancelling an operation before it starts now transitions directly to Cancelled
  without touching an uninitialized composite operation.
- Composite cancellation tolerates the short startup window before a group task
  has been created.
- Copy buffers are returned to the shared pool even after cancellation or I/O
  failure.

## Regression coverage added

- Monotonic local-copy byte progress, including intermediate and committed states.
- Checksum byte progress from zero through completion.
- Correct weighted progress across two operation stages.
- Empty operation groups do not alter progress or block execution.
- Cancellation before operation start is safe and does not call the composite.

The source tree contains **357 facts and 175 theories** after this iteration.

## Build, test, and run

### Prerequisites

- .NET 10 SDK.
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

The complete source tree is validated for solution/project/resource/Avalonia XML
structure, workflow YAML, stale pause references, and conflict or patch markers;
all modified/new C# files are delimiter-scanned and the package is integrity-
checked. The container does not include a .NET SDK,
and the official SDK download endpoints return HTTP 403. Compilation, automated
test execution, and Windows/Linux runtime verification therefore remain pending.

Do not treat these changes as production-verified until the commands above pass
on both Windows and Linux, especially before operating on irreplaceable files.

## Next priorities

1. Compile and execute the full solution on Windows and Linux.
2. Add archive extraction and archive creation byte progress.
3. Add a durable operation journal and staged-file crash recovery.
4. Define a consistent symbolic-link/junction policy for recursive operations.
5. Add copied-file verification and multi-rename undo journaling.