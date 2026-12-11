# Total Commander: Menu Structure

> **Scope:** English-language Windows menu reference for Total Commander, intended as a functional/UI design baseline. Total Commander allows customized menus, and exact items vary by version, plugins and configuration. This is a **structured reference**, not a byte-for-byte transcription of the latest default `.MNU` file. Entries marked as examples or optional should be verified against the target installation.

## Top-level menu bar

```text
Files | Mark | Commands | Net | Show | Configuration | Start | Help
```

## 1. Files

- Change Attributes…
- Show Properties… (`Alt+Enter`)
- Associate (Windows overall)…
- Associate Internal (only Total Commander)…
- Calculate Occupied Space… (`Ctrl+L`)
- Show Occupied Space (`Shift+Alt+Enter`)
- Find Files… (`Alt+F7`)
- Compare Contents…
- Compare Contents (Internal)…
- Synchronize Directories…
- Multi-Rename Tool… (`Ctrl+M`)
- **Pack**
  - Pack Files… (`Alt+F5`)
  - Unpack Files… (`Alt+F9`)
  - Test Archive(s) (`Shift+Alt+F9`)
  - Open Self Extracting Archive (`Ctrl+PgDn`)
  - Configure ZIP Packer…
  - Configure other Packing Programs…
- **Split**
  - Split File…
  - Combine Files…
- **Encode**
  - Encode File (MIME, UUE, XXE)…
  - Decode File (MIME, UUE, XXE, BinHex)…
- **Checksum**
  - Create CRC Checksums (SFV, MD5 or SHA format)…
  - Verify CRC Checksums (from SFV, MD5 or SHA files)…
- **Print**
  - Print Directory…
  - Print Directory with Subdirs…
  - Print File Contents (`Ctrl+F9`)
- **Copy Names**
  - Copy File Name to Clipboard
  - Copy Path + File Name to Clipboard
  - Copy Network Path + File Name to Clipboard
  - Copy File Name + All Columns to Clipboard
  - Copy Path + File Name + All Columns to Clipboard
  - Copy Network Path + File Name + All Columns to Clipboard
  - Copy File Name + All Columns to File…
  - Copy Source Path to Clipboard
  - Copy Target Path to Clipboard
- **Basic File Handling**
  - Show… (`F3`)
  - Show (without plugins)… (`Shift+Alt+F3`)
  - Edit… (`F4`)
  - Copy… (`F5`)
  - Copy (Same Panel)… (`Shift+F5`)
  - Rename/Move… (`F6`)
  - Rename (Inline) (`Shift+F6`)
  - New Folder… (`F7`)
  - Delete… (`F8` / `Delete`)
  - Copy to Clipboard (`Ctrl+C`)
  - Cut to Clipboard (`Ctrl+X`)
  - Paste from Clipboard (`Ctrl+V`)
- Exit

## 2. Mark

- Select Group… (`Num +`)
- Unselect Group… (`Num -`)
- Select All (`Ctrl+A`)
- Unselect All
- Invert Selection (`Num *`)
- Select by Extension
- Save Selection
- Restore Selection
- Compare Directories
- Mark Newer / Different Files
- Copy Selected Names to Clipboard

## 3. Commands

- Directory Tree (`Alt+F10`)
- Search / Find Files (`Alt+F7`)
- System Information
- Volume Label
- Open Command Prompt
- Branch View (`Ctrl+B`)
- Go Back / Forward in Directory History
- Go to Parent Directory
- Go to Root Directory
- Swap Panels (`Ctrl+U`)
- Equalize Panels (`Alt+F2` or configurable)
- Synchronize Directories…
- Compare Directories
- Edit Comments

## 4. Net

- FTP Connect… (`Ctrl+F`)
- FTP New Connection…
- FTP Disconnect
- FTP Show Hidden Files
- Network Connections / Network Neighborhood
- Connect Network Drive…
- Disconnect Network Drive…
- Share Current Directory…
- Unshare Directory…
- Send Files by E-mail… (where available)

## 5. Show

- Brief (`Ctrl+F1`)
- Full (`Ctrl+F2`)
- Comments (`Ctrl+Shift+F2`)
- Tree (`Ctrl+F8`)
- Quick View (`Ctrl+Q`)
- Thumbnails (`Ctrl+Shift+F1`)
- Custom Columns
- Custom View Modes
- All Files (`Ctrl+F10`)
- Only Programs (`Ctrl+F11`)
- Custom Filter (`Ctrl+F12`)
- Sort by Name
- Sort by Extension
- Sort by Size
- Sort by Date/Time
- Unsorted
- Reverse Order
- Refresh (`Ctrl+R`)

## 6. Configuration

- Options…
- Button Bar…
- Change Main Menu…
- Change Settings Files Directly
- Save Position
- Save Settings
- Layout / Display Options
- Configure Keyboard Shortcuts
- Configure Internal Associations
- Configure Plugins

## 7. Start

- **User-defined commands** (the contents are configurable)
- Edit Start Menu…
- Change Start Menu…

## 8. Help

- Contents / Help (`F1`)
- Keyboard Shortcuts
- About Total Commander…
- Registration / License Information
- Visit Total Commander Website

## Implementation notes

1. Treat **Files, Mark, Commands, Net, Show, Configuration, Start, Help** as the primary menu categories.
2. Distinguish built-in commands from user-customized menu entries and installed plugin actions.
3. Store menu nodes separately from command implementations so shortcuts, localization and visibility can be configured.
4. Many commands also appear on the function-key bar, toolbar or context menus; those are separate UI surfaces.
5. For exact parity with a specific installed release, inspect its English menu resource (`WCMD_ENG.MNU` or the corresponding default menu resource) and `TOTALCMD.INC` command identifiers.

## Sources

- [Total Commander help index](https://tcmd.madsenworld.dk/onlinehelp/totalcmd.chm/main_index.htm)
- [English WCMD_ENG.MNU menu resource (community repository)](https://github.com/xhoskin/totalcmd-new/blob/master/Language/WCMD_ENG.MNU)
- [TotalcmdWiki internal command list](https://www.ghisler.ch/wiki/index.php?title=List_of_internal_commands)

**Accuracy note:** The Files section follows the referenced English menu resource closely; other sections are a functional grouping of known Total Commander commands, not a verified exact ordering of the default menu in a particular release.
