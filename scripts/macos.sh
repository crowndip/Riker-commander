cd ../src/RikerCommander

# Restore
/usr/local/bin/dotnet restore -r osx-x64

# Build
/usr/local/bin/dotnet msbuild -t:BundleApp -p:RuntimeIdentifier=osx-x64 -property:Configuration=Release

# Create icon
cp Assets/logo.icns bin/Release/net10.0/osx-x64/publish/RikerCommander.app/Contents/Resources/logo.icns

cd -
