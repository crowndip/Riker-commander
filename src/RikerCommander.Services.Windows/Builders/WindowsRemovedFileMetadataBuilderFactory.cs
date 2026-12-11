using RikerCommander.Services.Windows.Interfaces;

namespace RikerCommander.Services.Windows.Builders;

public class WindowsRemovedFileMetadataBuilderFactory : IWindowsRemovedFileMetadataBuilderFactory
{
    public IWindowsRemovedFileMetadataBuilder Create() => new WindowsRemovedFileMetadataBuilder();
}