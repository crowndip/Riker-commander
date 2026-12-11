using RikerCommander.Services.Linux.Interfaces.Builders;

namespace RikerCommander.Services.Linux.Builders;

public class LinuxRemovedFileMetadataBuilderFactory : ILinuxRemovedFileMetadataBuilderFactory
{
    public ILinuxRemovedFileMetadataBuilder Create() => new LinuxRemovedFileMetadataBuilder();
}