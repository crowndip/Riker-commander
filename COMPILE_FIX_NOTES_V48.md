# V48 compile remediation and static review

Baseline: full V46 source, with V47 corrections carried forward.
Input: CompileErrors2.xlsx (82 diagnostics: 47 primary errors, 2 dependent metadata errors, 33 warnings).

## Fixes in this iteration
- CS0234 (45 occurrences): explicitly use `global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this)` to prevent the nested `RikerCommander.Avalonia` namespace from shadowing the framework's `Avalonia` namespace.
- CS0120 (2 occurrences): `FilesPanelView` now resolves the actual named child `DirectorySelectorView` instance via `FindControl`, rather than using its class name to access an instance property.
- CS0006 (2 occurrences): dependent errors should clear once the application assembly compiles; not an independent missing source file.
- Retains V47 named-control fixes and `global::Avalonia.Layout` resolution.

## Deep static review
- Checked ZIP entries and XML parsing of all project and XAML files.
- Checked named-control lookups in the three previously failing views against the corresponding XAML declarations.
- Checked remaining unqualified `Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this)` references.
- No .NET SDK installed here. Actual restore/build/test cannot be performed, so this is a **first-build candidate**, not a verified clean build.
- Analyzer warnings (AVA2003, RXUIBIND010, CA1416, xUnit2000/2013/1026) were reported in the spreadsheet and are not all addressed in this iteration. They are distinct from the 49 reported build errors.

## First compilation
From the solution root, using .NET 10 SDK:
```powershell
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --no-restore -c Debug
```
If compilation fails, export the complete build output and provide it for targeted corrections.
