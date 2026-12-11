using System;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Configuration;

namespace RikerCommander.Services.Archive;

public class ArchiveTypeMapper : IArchiveTypeMapper
{
    private readonly IPathService _pathService;
    private readonly ArchiveTypeMapperConfiguration _configuration;

    public ArchiveTypeMapper(
        IPathService pathService,
        ArchiveTypeMapperConfiguration configuration)
    {
        _pathService = pathService;
        _configuration = configuration;
    }

    public ArchiveType? GetArchiveTypeFrom(string filePath)
    {
        var fileName = _pathService.GetFileNameWithoutExtension(filePath);
        var extension = _pathService.GetExtension(filePath).ToLowerInvariant();
        if (fileName.EndsWith(".tar", StringComparison.OrdinalIgnoreCase))
        {
            extension = "tar." + extension;
        }

        return _configuration.ExtensionToArchiveTypeDictionary.TryGetValue(extension, out var result)
            ? result
            : (ArchiveType?) null;
    }
}