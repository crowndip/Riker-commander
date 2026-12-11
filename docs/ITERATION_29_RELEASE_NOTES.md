# Riker Commander iteration 29 release notes

Version: **0.5.9**  
Date: **2026-12-08**

## Total Commander menu parity

Iteration 29 completes the screenshot-level **Commands → Background Transfer Manager** workflow with a durable copy/move queue and direct queue controls.

### Durable copy and move queue

- Copy and move descriptors are written atomically before execution begins.
- Jobs run serially, in visible queue order, so later transfers do not compete with the active transfer.
- Completed or cancelled jobs are removed from the durable queue only after their final state is recorded.
- An unreadable or malformed queue document is quarantined instead of being executed.
- Queue files are bounded to 10,000 jobs and 250,000 file mappings per job.

### Pause, resume and restart recovery

- Queued transfers pause immediately.
- Pausing an active transfer cancels the current transactionally staged file, keeps the durable descriptor and returns the transfer to the paused queue.
- Resume rebuilds the operation from unfinished mappings. Already committed destinations are considered complete only when source and destination size and modification time match.
- Interrupted jobs found after process restart are restored paused, preventing unattended destructive move retries.
- Per-job up/down controls reorder queued work; the active job cannot be reordered.
- Cancellation removes queued work immediately or cancels the active operation through its existing cancellation pipeline.

### Manager integration

The existing manager now displays:

- queued, running or paused state;
- progress for the current attempt;
- pause/resume controls;
- queue-order controls;
- cancellation for queued and active jobs;
- the existing finished-transfer history.

## Regression coverage

Tests were added or updated for:

- durable commit before a transfer is released to execution;
- removal of a completed transfer from the persistent queue;
- restart restore in a paused state;
- explicit resume of restored work;
- routing copy and move operations through the transfer queue.

## Tracking impact

| Status | Iteration 28 | Iteration 29 |
|---|---:|---:|
| Implemented | 72 | **73** |
| Partial | 11 | **10** |
| Missing | 0 | **0** |
| Total screenshot actions | 83 | 83 |

All **138** main-menu leaves remain command-bound. Remaining screenshot-level partials are platform network-connection management, managed FTP/FTPS/SFTP workflows, legacy physical PORT transport, plugin-defined columns, richer thumbnails and additional Quick View providers.

## Build status

The source targets **.NET SDK 10.0.100 / `net10.0`**. The processing environment did not contain `dotnet`, MSBuild or a C# compiler, and direct SDK installation was blocked by the sandbox network policy. Structural verification was completed, but no successful build or test run is claimed.
