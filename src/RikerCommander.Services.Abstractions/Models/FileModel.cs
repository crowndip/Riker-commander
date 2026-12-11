using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions.Models;

public class FileModel : NodeModelBase
{
    public long SizeBytes { get; set; }

    public FileType Type { get; set; }

    public string Extension { get; set; }
}