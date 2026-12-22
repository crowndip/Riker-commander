using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions.Models.State;

public class CreateArchiveStateModel
{
    public ArchiveType ArchiveType { get; set; }

    public int CompressionLevel { get; set; } = 5;
}