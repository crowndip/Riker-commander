# Riker Commander V49: first-build candidate

Base: complete V48 source, incorporating all earlier V46-V48 fixes. Input: CompileErrors3.xlsx (47 diagnostics: 8 errors and 39 warnings).

## Changes
- AVLN2000: removed unsupported DataGrid alternating background setter; corrected TextBox scroll viewer attached properties; replaced ContextMenuOpening with Opened and updated handler signature; corrected Popup PlacementMode to Placement.
- CS0006: expected downstream consequence of the XAML build errors; not independently fixed or verified.
- AVLN2208: replaced nested ComboBoxItem template containers with content controls.
- AVLN5001: replaced obsolete TextBox.Watermark with PlaceholderText.
- AVA2003: checked desktop application lifetime before accessing or shutting it down.
- CA1416: guarded shared volume-label setter with OperatingSystem.IsWindows and annotated Windows-specific icon methods.
- xUnit2000: corrected expected/actual order in factory tests.
- xUnit2013: changed a single-count assertion to Assert.Single.

## Still requiring validation
- RXUIBIND010 and xUnit1026 remain; these require careful semantic changes, not blind suppression.
- CA1416 at call sites may remain; platform-specific methods should be invoked only on Windows.
- `ContextMenu.Opened` handling should be verified interactively after build.
- DataGrid alternating row styling is temporarily omitted rather than replaced; appearance may differ.
- No .NET SDK is installed in this environment. No restore, compilation, or test execution has occurred. This archive is prepared for a **first build**, not certified build-clean.

## First build
```powershell
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --no-restore -c Debug
dotnet test RikerCommander.sln --no-build -c Debug
```
