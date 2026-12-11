# Security review V45 and fixed-vulnerability ledger

Baseline: OneDrive V41, with security changes from V42-V44 reconstructed and new V45 logging hardening. Earlier generated V44 archive was not available for direct extraction in this session.

| ID | Severity | Finding | Status |
|---|---|---|---|
| SEC-001 | High | ZIP traversal and Unix symlink extraction | Fixed in source; runtime test pending |
| SEC-002 | High | ZIP extraction resource exhaustion | Fixed in source: 10,000 entries / 2 GiB declared size; runtime test pending |
| SEC-003 | Medium | ZIP overwrite and case-sensitive containment | Fixed in source; runtime test pending |
| SEC-004 | High | CI executes unpinned remote Codecov script | Fixed in source: downloader disabled |
| SEC-005 | Medium | CI permissions unspecified | Fixed in source: contents read-only |
| SEC-006 | Low | CI job without time limit | Fixed in source: 30-minute timeout |
| SEC-007 | Medium | Configured log filename can escape log directory | Fixed in source: reject rooted and path-containing names |
| SEC-008 | Review | SFTP host key validation | Existing SHA256 host-key pinning retained |
| SEC-009 | Open | NuGet vulnerabilities, archive TOCTOU, remote protocols, process launch, credentials | Not fully reviewed or tested |

## Verification status
Archive integrity and manifest verified. .NET SDK unavailable, so restore, compilation, tests and NuGet audit not performed. This is not a claim that the project is vulnerability-free or that compilation succeeds.

## Build instructions
From solution directory run `dotnet restore`, `dotnet build -c Release`, `dotnet test -c Release`, and `dotnet list package --vulnerable --include-transitive`.
