using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions.Archive;

public interface IArchiveProcessorFactory
{
    IArchiveReader CreateReader(ArchiveType archiveType, string password = null);

    IArchiveWriter CreateWriter(ArchiveType archiveType, int compressionLevel = 5);
}