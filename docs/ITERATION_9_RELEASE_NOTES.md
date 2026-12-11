# Riker Commander / RikerCommander iteration 9

This archive is the complete cumulative source project, not a patch. It contains
the full solution, all source projects and tests, Avalonia resources, packaging
scripts, previous iteration notes, and the changes described below.

## Version

Iteration 9 updates the application and bundle version to **0.3.4**.

## Stability update: verified transactional copies

Local file copies remain staged beside their destination and are now verified
before the atomic commit:

1. source bytes are hashed incrementally with SHA-256 while being copied;
2. the staged file is flushed, including an operating-system flush for a
   `FileStream`;
3. the staged file is read back and hashed;
4. unequal hashes fail the operation and prevent the destination replacement;
5. cancellation and failure still remove the temporary file on a best-effort
   basis; and
6. copy progress remains monotonic, with the final twenty percent reserved for
   verification, metadata, and commit.

This verifies the bytes that RikerCommander actually read from the source during the
copy. It does not yet provide a durable operation journal or post-crash recovery.

## Feature update: selective multi-rename

The multi-rename preview now has an **Include** checkbox for every row, together
with **Include all** and **Include none** controls. Only included, changed rows are
executed.

Selection changes are revalidated immediately. An excluded source remains an
occupied filesystem item, so an included row cannot overwrite it accidentally.
Rule-level errors such as an invalid regular expression are retained when a row
is excluded and restored if it is included again.

## Regression coverage added

- a copy-verification mismatch cannot commit the staged file;
- excluded multi-rename rows are not staged or finalized; and
- an excluded source path still blocks another row from using its name.

## Build, test, and run

### Prerequisites

- .NET 10 SDK (10.0.100 or a newer .NET 10 feature band);
- Linux desktop libraries required by Avalonia for your distribution.

From the extracted project root:

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --no-restore --configuration Release
dotnet test RikerCommander.sln --no-build --configuration Release
dotnet run --project src/RikerCommander/RikerCommander.csproj --framework net10.0
```

Optional .NET 8 compatibility publish:

```bash
dotnet publish src/RikerCommander/RikerCommander.csproj \
  --configuration Release \
  --framework net8.0 \
  --self-contained false
```

## Verification status in this delivery environment

The source tree was checked for project/resource/XML structure, changed C#
delimiter balance, interface implementation consistency, conflict markers, and
temporary build artifacts. The final ZIP was also integrity-tested.

The delivery container does not include a .NET SDK, and the available Microsoft
SDK/package endpoints return HTTP 403. Compilation, automated test execution, and
Windows/Linux runtime verification therefore remain pending. Run the commands
above before using the application on irreplaceable data.

## Next priorities

1. Compile and execute the full solution and all tests on Windows and Linux.
2. Add a durable operation journal, staged-file discovery, and crash recovery.
3. Add multi-rename sorting, saved presets, and an undo journal.
4. Define a consistent symbolic-link/junction policy for recursive operations.
5. Begin the read-only internal text/hex viewer after the stability baseline passes.