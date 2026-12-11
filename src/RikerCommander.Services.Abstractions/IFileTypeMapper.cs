using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions;

public interface IFileTypeMapper
{
    FileContentType GetFileType(string extension);
}