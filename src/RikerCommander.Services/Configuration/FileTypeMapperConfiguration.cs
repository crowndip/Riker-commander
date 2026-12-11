using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Configuration;

public class FileTypeMapperConfiguration
{
    public Dictionary<FileContentType, string[]> FileTypeToExtensionDictionary { get; set; }

    public FileTypeMapperConfiguration()
    {
        FileTypeToExtensionDictionary = new Dictionary<FileContentType, string[]>();
    }
}