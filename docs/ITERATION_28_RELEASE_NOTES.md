# Riker Commander iteration 28 release notes

Version: **0.5.8**  
Date: **2026-12-08**

## Total Commander menu parity

Iteration 28 converts the remaining Files → Print substitute into an integrated native-print workflow while preserving the existing three submenu actions and `Ctrl+F9` route.

### Files → Print

- **Print directory listing** opens a dedicated preview and native queue chooser.
- **Print directory listing including subdirectories** uses the same workflow with breadth-first recursion.
- **Print file content** previews bounded text files and delegates arbitrary formats to their registered native application's print verb.
- Native queues are discovered with Windows printer management or CUPS `lpstat`.
- The default queue is selected first and clearly identified.
- Copies, A4/Letter/Legal/A3 paper and portrait/landscape controls are available.
- CUPS jobs receive copies, media and orientation through isolated `lp` arguments.
- Windows jobs use the selected queue through `Print`/`PrintTo`; paper and orientation follow that printer driver's configured defaults.
- Printer names and source paths are never interpolated into `cmd`, `/bin/sh` or an unquoted shell command.

### Directory-document safety

- Current-directory and recursive listings include modification time, byte size or `<DIR>`, and relative name.
- Recursive traversal does not follow reparse points.
- Enumeration errors are recorded in the document instead of aborting the whole listing.
- A 100,000-entry safety limit prevents unbounded print documents.
- The UI preview is capped at 30,000 characters while the complete document is submitted.

## Regression coverage

Six tests were added for:

- CUPS printer parsing and default-queue ordering;
- Windows printer parsing with spaces in queue names;
- argument isolation for hostile-looking CUPS printer/path values;
- PowerShell single-quoted-literal escaping;
- recursive versus current-directory listings;
- directory-listing safety limits.

## Tracking impact

| Status | Iteration 27 | Iteration 28 |
|---|---:|---:|
| Implemented | 71 | **72** |
| Partial | 12 | **11** |
| Missing | 0 | **0** |
| Total screenshot actions | 83 | 83 |

All **138** main-menu leaves remain command-bound. Remaining screenshot-level partials are durable transfer queues, network/FTP provider workflows, legacy physical PORT transport, plugin-defined columns/previews, richer thumbnails and Quick View providers.

## Build status

The source targets **.NET SDK 10.0.100 / `net10.0`**. The processing environment did not contain `dotnet`, MSBuild, `csc`, or `mcs`, so this iteration is structurally validated and ready for its first compilation but no successful build is claimed.
