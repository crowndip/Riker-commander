using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Configuration;

public class ArchiveTypeMapperConfiguration
{
    public Dictionary<string, ArchiveType> ExtensionToArchiveTypeDictionary { get; set; }

    public ArchiveTypeMapperConfiguration()
    {
        ExtensionToArchiveTypeDictionary = new Dictionary<string, ArchiveType>();
    }
}