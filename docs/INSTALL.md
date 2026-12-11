# Installing Riker Commander

## Requirements

- Windows, Linux, or macOS
- .NET SDK 10.0.100 or a compatible .NET 10 feature band for source builds
- Network access to restore NuGet packages on the first build

No prebuilt Riker Commander packages are published from this source archive. Links belonging to the upstream product were intentionally removed during the full rebranding so they are not mistaken for Riker Commander releases.

## Build from source

From the extracted project root:

```bash
dotnet restore RikerCommander.sln
dotnet build RikerCommander.sln --configuration Release --no-restore
dotnet test RikerCommander.sln --configuration Release --no-build
dotnet run --project src/RikerCommander/RikerCommander.csproj --framework net10.0
```

## Publish

Framework-dependent portable publish:

```bash
dotnet publish src/RikerCommander/RikerCommander.csproj \
  --configuration Release \
  --framework net10.0 \
  --self-contained false
```

Platform-specific self-contained scripts are available under `scripts/`:

- `windows.sh`
- `linux.sh`
- `macos.sh`
- `deb.sh`
- `rpm.sh`

The executable identity is `riker-commander` (`riker-commander.exe` on Windows). Linux desktop integration is defined in `riker-commander.desktop`.
