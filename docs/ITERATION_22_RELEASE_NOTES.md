# RikerCommander 0.5.2 — iteration 22 menu parity pass

Iteration 22 starts from the complete Riker Commander V21 source archive and closes three additional Total Commander screenshot behavior gaps while adding the missing shortcut aliases shown in the reference menus.

## Files menu

- **Decode File (MIME,UUE,XXE,BinHex)** now supports classic BinHex 4.0/HQX input.
- The decoder validates colon framing, the BinHex six-bit alphabet, run-length sequences, header and fork lengths, and the header/data/resource CRC-16 values.
- The embedded file name is constrained to a safe leaf name and existing files are never silently overwritten.
- The cross-platform workflow writes the decoded data fork. The validated resource fork and Finder metadata remain available in the decode result for platform-specific use.
- Added an independently generated known-value BinHex vector and a corrupted-CRC rejection test.

## Commands menu

- Added **Directory Hotlist** directly to the Commands menu.
- `Ctrl+D` now opens the hotlist, matching Total Commander instead of toggling the current favourite directly.
- The chooser uses the existing persistent favourite-directory service: enter a number to navigate, `+` to add the current directory, or `-` to remove it.
- The existing favourite-directory bar remains available for direct visual management.

## Show menu

- Added the screenshot's dedicated `*v5*` preset.
- The preset applies a case-insensitive name filter to the active panel's current directory.

## Shortcut parity

- Added `Num +`, `Num -`, `Num *`, `Ctrl+Num +`, `Ctrl+Num -`, `Alt+Num +`, and `Num /` Mark aliases.
- Added `Ctrl+F3` through `Ctrl+F7` sorting aliases.
- Added `Ctrl+F10` and `Ctrl+F12` filter aliases.
- Added `Alt+Left` directory-history navigation.

## Status

- Screenshot tracker: **83/83 rows classified**, with **59 Implemented**, **24 Partial**, and **0 Missing**.
- Main menu: **137/137 leaves command-bound**, with **0 disabled/no-op leaves**.
- Stable command identifiers: **126/126 handled**.
- The source targets .NET SDK 10.0.100. Static validation was performed in the processing environment; a successful compilation is not claimed because no .NET SDK/compiler is installed there.
