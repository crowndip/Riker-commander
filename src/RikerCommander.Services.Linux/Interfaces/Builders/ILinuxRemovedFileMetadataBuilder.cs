using System;

namespace RikerCommander.Services.Linux.Interfaces.Builders;

public interface ILinuxRemovedFileMetadataBuilder
{
    ILinuxRemovedFileMetadataBuilder WithFilePath(string filePath);

    ILinuxRemovedFileMetadataBuilder WithRemovingDateTime(DateTime removingDateTime);

    string Build();
}