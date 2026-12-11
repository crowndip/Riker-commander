# V46 compile-error remediation (first-build candidate)

Source: complete Riker-Commander-V46 archive. Error inventory: CompileErrors.xlsx, which references V45 paths.

Changes:
- Replaced unresolved generated `InitializeComponent()` calls in application XAML code-behind with explicit `AvaloniaXamlLoader.Load(this)` calls.
- Added typed `FindControl<T>` accessors for missing named controls in MainWindow, FilesPanelView, and DirectorySelectorView.
- Exposed DirectorySelectorView.DirectoryTextBox for the existing parent control code.
- Disambiguated `Avalonia.Layout` namespace in MainWindow with `global::`.
- Removed redundant Microsoft.Win32.Registry package reference if present.

**Verification:** ZIP integrity and source edits checked. No .NET SDK installed in this execution environment; compilation, package restore, tests, and XAML runtime behavior have NOT been verified. Analyzer warnings in the supplied workbook may remain. Run `dotnet restore` and `dotnet build` in a .NET 10 SDK environment and capture any remaining errors.
