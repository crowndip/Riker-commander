# Riker Commander iteration 27 release notes

Version: **0.5.7**  
Date: **2026-12-08**

## Total Commander menu parity

Iteration 27 converts two remaining text/prompt substitutes into integrated visual workflows while retaining the existing portable configuration files.

### Files → Internal Associations

- Opens a dedicated ordered association editor instead of the external text editor.
- Supports adding, removing, and reordering wildcard rules.
- Uses the native file picker to select an application or executable.
- Makes first-match-wins behavior explicit in the UI.
- Rejects empty rules, duplicate wildcard masks, field separators and embedded newlines.
- Saves with a same-directory temporary file and atomic replacement.
- Continues to read the existing `wildcard|executable` format.

### Show → Custom View Modes

- Opens a dedicated visual manager instead of prompting for a mode name.
- Supports named layouts with extension, size, date and comment column toggles.
- Supports ordered optional directory masks with `*`, `?`, and semicolon-separated alternatives.
- Uses the native directory picker to create a folder rule.
- Saves modes atomically and applies the selected mode immediately.
- Automatically applies the first matching mode whenever either panel changes directory.
- Continues to read legacy `name|columns` rows as manual-only modes.

## Regression coverage

Added tests for:

- internal-association parsing and ordered preservation;
- atomic association-file round trips;
- case-insensitive duplicate wildcard rejection;
- legacy and automatic custom-view-mode parsing;
- cross-separator wildcard matching and first-match precedence;
- atomic custom-view-mode round trips;
- rejection of modes with no visible detail columns.

## Tracking impact

| Status | Iteration 26 | Iteration 27 |
|---|---:|---:|
| Implemented | 69 | **71** |
| Partial | 14 | **12** |
| Missing | 0 | **0** |
| Total screenshot actions | 83 | 83 |

All **138** main-menu leaves remain command-bound. Remaining screenshot-level partials are native printing, durable transfer queues, network/FTP provider workflows, legacy physical PORT transport, plugin-defined columns/previews, richer thumbnails and Quick View providers.

## Build status

The source targets **.NET SDK 10.0.100 / `net10.0`**. The processing environment did not contain `dotnet`, MSBuild, `csc`, or `mcs`, so this iteration is structurally validated and ready for its first compilation but no successful build is claimed.
