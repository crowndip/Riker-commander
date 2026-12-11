using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions.Archive;

public interface IArchiveTypeMapper
{
    ArchiveType? GetArchiveTypeFrom(string filePath);
}